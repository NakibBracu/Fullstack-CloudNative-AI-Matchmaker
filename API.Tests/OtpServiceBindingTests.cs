using API.Enums;
using API.Services;
using API.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Polly;
using StackExchange.Redis;

namespace API.Tests;

/// <summary>
/// OtpService against a real Redis (in a test container). Covers the MFA setup rule that an OTP
/// is bound to the phone number it was sent to, and that unbound OTPs (login, password reset)
/// work exactly as before. Every test uses a new challenge id, so tests cannot see each other's keys.
/// </summary>
[Collection("Redis")]
public sealed class OtpServiceBindingTests(RedisFixture redis)
{
    private const string Email = "user@test.com";
    private const string Phone = "+8801712345678";
    private const string OtherPhone = "+8801811111111";

    private OtpService CreateService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["OtpSettings:HmacSecret"] = "test-hmac-secret" })
            .Build();

        var circuitBreaker = Policy
            .Handle<RedisException>()
            .Or<RedisTimeoutException>()
            .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));

        // The scope factory is only used for the database fallback when Redis is down,
        // which these tests never reach.
        return new OtpService(
            redis.Connection,
            config,
            NullLogger<OtpService>.Instance,
            Substitute.For<IServiceScopeFactory>(),
            circuitBreaker);
    }

    [Fact]
    public async Task BoundOtp_VerifiesWithTheSamePhone()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaSetup, Phone);

        var (isValid, email, _) = await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup, Phone);

        Assert.True(isValid);
        Assert.Equal(Email, email);
    }

    [Fact]
    public async Task BoundOtp_FailsWithADifferentPhone_AndSpendsAnAttempt()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaSetup, Phone);

        var (isValid, email, attemptsLeft) = await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup, OtherPhone);

        Assert.False(isValid);
        Assert.Equal(string.Empty, email);
        Assert.Equal(2, attemptsLeft);
    }

    [Fact]
    public async Task BoundOtp_StillVerifiesWithTheRightPhone_AfterAWrongPhoneAttempt()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaSetup, Phone);

        await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup, OtherPhone);
        var (isValid, _, _) = await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup, Phone);

        Assert.True(isValid);
    }

    [Fact]
    public async Task BoundOtp_FailsWhenVerifiedWithoutAPhone()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaSetup, Phone);

        var (isValid, _, _) = await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup);

        Assert.False(isValid);
    }

    [Fact]
    public async Task BoundOtp_IsLockedAfterThreeWrongPhoneAttempts()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaSetup, Phone);

        for (var i = 0; i < 3; i++)
            await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaSetup, OtherPhone);

        // The Redis key is deleted after the third miss.
        Assert.False(await redis.Connection.GetDatabase().KeyExistsAsync($"otp:{challengeId}"));
    }

    [Fact]
    public async Task UnboundOtp_WorksAsBefore()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaLogin);

        var (isValid, email, _) = await svc.VerifyOtpWithAttemptsAsync(challengeId, otp, OtpPurpose.MfaLogin);

        Assert.True(isValid);
        Assert.Equal(Email, email);
    }

    [Fact]
    public async Task UnboundOtp_WrongCode_StillFails()
    {
        var svc = CreateService();
        var (challengeId, otp) = await svc.GenerateOtpAsync(Email, OtpPurpose.MfaLogin);
        var wrongOtp = otp == "123456" ? "654321" : "123456";

        var (isValid, _, attemptsLeft) = await svc.VerifyOtpWithAttemptsAsync(challengeId, wrongOtp, OtpPurpose.MfaLogin);

        Assert.False(isValid);
        Assert.Equal(2, attemptsLeft);
    }
}
