using System.Security.Claims;
using API.Controllers;
using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Helpers;
using API.Interfaces;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using StackExchange.Redis;

namespace API.Tests;

/// <summary>
/// Tests the AI search endpoint (daily limit, refunds, Redis fallback) and the
/// profile-update re-index, with every dependency mocked. No Docker needed.
/// </summary>
public sealed class MembersControllerAiTests
{
    private const string UserId = "todd-id";
    private const string RemainingHeader = "X-Remaining-AI-Searches";

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IMemberRepository _members = Substitute.For<IMemberRepository>();
    private readonly IAiMatchService _ai = Substitute.For<IAiMatchService>();
    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly IConnectionMultiplexer _redis = Substitute.For<IConnectionMultiplexer>();
    private readonly IDatabase _db = Substitute.For<IDatabase>();
    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private readonly MembersController _controller;
    private long _redisCounter;

    public MembersControllerAiTests()
    {
        _uow.MemberRepository.Returns(_members);
        _redis.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(_db);

        // A tiny in-memory stand-in for Redis INCR / DECR.
        _db.StringIncrementAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
           .Returns(_ => ++_redisCounter);
        _db.StringDecrementAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
           .Returns(_ => --_redisCounter);

        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).Returns(new PaginatedResult<Member>
        {
            Metadata = new PaginationMetadata(),
            Items = []
        });

        _controller = new MembersController(_uow, Substitute.For<IPhotoService>(), _ai, _jobs,
            NullLogger<MembersController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = NewHttpContext() }
        };
    }

    private static DefaultHttpContext NewHttpContext() => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId)], "test"))
    };

    private async Task<(int Status, string? Remaining)> SearchAsync(string? prompt = "a man who loves the ocean")
    {
        _controller.ControllerContext.HttpContext = NewHttpContext(); // fresh response headers per call
        var result = await _controller.GetAiMatches(new MemberParams { Prompt = prompt }, _redis, _memory);
        var status = result.Result switch
        {
            ObjectResult o => o.StatusCode ?? 200,
            StatusCodeResult s => s.StatusCode,
            _ => throw new InvalidOperationException("Unexpected result")
        };
        var header = _controller.Response.Headers.TryGetValue(RemainingHeader, out var h) ? h.ToString() : null;
        return (status, header);
    }

    private void RedisIsDown() =>
        _db.StringIncrementAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
           .Throws(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "redis down"));

    // ---------------- Input validation ----------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyPrompt_Returns400_AndSpendsNothing(string? prompt)
    {
        var (status, _) = await SearchAsync(prompt);

        Assert.Equal(400, status);
        Assert.Equal(0, _redisCounter);
        await _ai.DidNotReceiveWithAnyArgs().GetAiMatchesAsync(default!);
    }

    [Fact]
    public async Task PromptOver200Characters_Returns400()
    {
        var (status, _) = await SearchAsync(new string('a', 201));

        Assert.Equal(400, status);
        Assert.Equal(0, _redisCounter);
    }

    [Fact]
    public async Task PromptOfExactly200Characters_IsAllowed()
    {
        var (status, _) = await SearchAsync(new string('a', 200));
        Assert.Equal(200, status);
    }

    // ---------------- Daily limit ----------------

    [Fact]
    public async Task Search_SetsCurrentMemberId_SoOwnProfileIsExcluded()
    {
        await SearchAsync();
        await _ai.Received(1).GetAiMatchesAsync(Arg.Is<MemberParams>(p => p.CurrentMemberId == UserId));
    }

    [Fact]
    public async Task ThreeSearchesSucceed_ThenTheFourthIsBlockedWith403()
    {
        Assert.Equal((200, "2"), await SearchAsync());
        Assert.Equal((200, "1"), await SearchAsync());
        Assert.Equal((200, "0"), await SearchAsync());

        var (status, _) = await SearchAsync();

        Assert.Equal(403, status);
        await _ai.Received(3).GetAiMatchesAsync(Arg.Any<MemberParams>());
    }

    [Fact]
    public async Task DailyCounterKey_IsPerUserAndPerDay()
    {
        await SearchAsync();

        var expectedKey = $"ai_limit:{UserId}:{DateTime.UtcNow:yyyyMMdd}";
        await _db.Received(1).StringIncrementAsync(Arg.Is<RedisKey>(k => k == expectedKey), Arg.Any<long>(), Arg.Any<CommandFlags>());
    }

    // ---------------- Failures and refunds ----------------

    [Fact]
    public async Task EmbeddingProviderFailure_Returns502_AndRefundsTheSearch()
    {
        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).ThrowsAsync(new HttpRequestException("Gemini down"));

        var (status, remaining) = await SearchAsync();

        Assert.Equal(502, status);
        Assert.Equal("3", remaining);
        Assert.Equal(0, _redisCounter);
        await _db.Received(1).StringDecrementAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task QdrantOrOtherFailure_Returns503_AndRefundsTheSearch()
    {
        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).ThrowsAsync(new InvalidOperationException("Qdrant down"));

        var (status, remaining) = await SearchAsync();

        Assert.Equal(503, status);
        Assert.Equal("3", remaining);
        Assert.Equal(0, _redisCounter);
    }

    [Fact]
    public async Task RefundedSearches_DoNotCountTowardsTheLimit()
    {
        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).ThrowsAsync(new HttpRequestException("Gemini down"));
        for (var i = 0; i < 5; i++) Assert.Equal(502, (await SearchAsync()).Status);

        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).Returns(new PaginatedResult<Member> { Metadata = new(), Items = [] });

        Assert.Equal((200, "2"), await SearchAsync());
    }

    // ---------------- Redis outage ----------------

    [Fact]
    public async Task RedisDown_FallsBackToMemoryCounter_AndStillEnforcesTheLimit()
    {
        RedisIsDown();

        Assert.Equal((200, "2"), await SearchAsync());
        Assert.Equal((200, "1"), await SearchAsync());
        Assert.Equal((200, "0"), await SearchAsync());
        Assert.Equal(403, (await SearchAsync()).Status);
    }

    [Fact]
    public async Task RedisDown_FailedSearch_IsRefundedInMemory()
    {
        RedisIsDown();
        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).ThrowsAsync(new HttpRequestException("Gemini down"));

        Assert.Equal((502, "3"), await SearchAsync());

        _ai.GetAiMatchesAsync(Arg.Any<MemberParams>()).Returns(new PaginatedResult<Member> { Metadata = new(), Items = [] });
        Assert.Equal((200, "2"), await SearchAsync());
    }

    // ---------------- Profile update re-index ----------------

    private Member Todd() => new()
    {
        Id = UserId, DisplayName = "Todd", Gender = "male", City = "Cliff", Country = "BIOT",
        Description = "old placeholder bio", DateOfBirth = new DateOnly(1990, 2, 7),
        ImageUrl = "https://img/todd.jpg",
        User = new AppUser { DisplayName = "Todd" }
    };

    [Fact]
    public async Task UpdateMember_QueuesReindex_WithTheNewBio()
    {
        _members.GetMemberForUpdate(UserId).Returns(Todd());
        _uow.Complete().Returns(true);
        var queued = new List<(Job Job, IState State)>();
        _jobs.Create(Arg.Do<Job>(j => queued.Add((j, null!))), Arg.Do<IState>(s => queued[^1] = (queued[^1].Job, s)));

        var result = await _controller.UpdateMember(new MemberUpdateDto { Description = "Scuba diving instructor", City = "Dhaka" });

        Assert.IsType<NoContentResult>(result);
        var (job, state) = Assert.Single(queued);
        Assert.Equal(nameof(API.Jobs.ProfileIndexingJob.IndexUserProfileAsync), job.Method.Name);
        Assert.IsType<EnqueuedState>(state);

        var dto = Assert.IsType<CreateProfileVectorDto>(job.Args[0]);
        Assert.Equal(UserId, dto.UserId);
        Assert.Equal("Scuba diving instructor", dto.Description);
        Assert.Equal("Dhaka", dto.City);
        Assert.Equal("BIOT", dto.Country);
        Assert.Equal("male", dto.Gender);
        Assert.Equal("https://img/todd.jpg", dto.ImageUrl);
        Assert.Equal(new DateOnly(1990, 2, 7).CalculateAge(), dto.Age);
    }

    [Fact]
    public async Task UpdateMember_WhenSaveFails_DoesNotQueueReindex()
    {
        _members.GetMemberForUpdate(UserId).Returns(Todd());
        _uow.Complete().Returns(false);

        var result = await _controller.UpdateMember(new MemberUpdateDto { Description = "new bio" });

        Assert.IsType<BadRequestObjectResult>(result);
        _jobs.DidNotReceiveWithAnyArgs().Create(default!, default!);
    }
}
