using System.Net;
using API.DTOs;
using API.Helpers;
using API.Services;
using API.Tests.Fakes;
using API.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace API.Tests;

/// <summary>
/// Exercises AiMatchService against a real Qdrant (in a test container) and a fake Gemini.
/// The collection is wiped before every test so tests can't see each other's profiles.
/// </summary>
[Collection("Qdrant")]
public sealed class AiMatchServiceTests(QdrantFixture qdrant) : IAsyncLifetime
{
    private const string Collection = "ai_profiles_v2";
    private const string ApiKey = "test-key-123";

    private readonly FakeGeminiHandler _gemini = new();
    private QdrantClient Qdrant => qdrant.Client;

    public async Task InitializeAsync()
    {
        if (await Qdrant.CollectionExistsAsync(Collection))
            await Qdrant.DeleteCollectionAsync(Collection);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private AiMatchService CreateService(string? apiKey = ApiKey)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = apiKey })
            .Build();
        return new AiMatchService(Qdrant, new HttpClient(_gemini), config);
    }

    private static CreateProfileVectorDto Profile(string id, string gender, int age, string bio, string city = "Dhaka") => new()
    {
        UserId = id, DisplayName = id, Gender = gender, Age = age, Description = bio,
        City = city, Country = "Bangladesh", ImageUrl = $"https://img/{id}.jpg"
    };

    private static MemberParams Search(string prompt, string? currentMemberId = "searcher") => new()
    {
        Prompt = prompt, CurrentMemberId = currentMemberId, PageNumber = 1, PageSize = 10
    };

    private static string ParserJson(string? gender = null, int? minAge = null, int? maxAge = null, string semantic = "") =>
        $$"""{"gender": {{(gender is null ? "null" : $"\"{gender}\"")}}, "minAge": {{(minAge?.ToString() ?? "null")}}, "maxAge": {{(maxAge?.ToString() ?? "null")}}, "semanticPrompt": "{{semantic}}"}""";

    private async Task SeedAsync(AiMatchService svc, params CreateProfileVectorDto[] profiles)
    {
        foreach (var p in profiles) await svc.UpsertProfileVectorAsync(p);
    }

    // ---------------- Ranking ----------------

    [Fact]
    public async Task Search_ReturnsClosestMeaningFirst()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("gamer", "male", 30, "I love gaming and video games"),
            Profile("diver", "male", 30, "Scuba diving instructor who lives by the ocean"),
            Profile("hiker", "male", 30, "Weekend hiking on mountain trails"));
        _gemini.ParserReplyText = ParserJson(semantic: "loves scuba diving and the ocean");

        var result = await svc.GetAiMatchesAsync(Search("a man who loves scuba diving and the ocean"));

        Assert.Equal("diver", result.Items.First().Id);
    }

    // ---------------- Hard filters ----------------

    [Fact]
    public async Task Search_AppliesGenderAndAgeExtractedByAi()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("f25", "female", 25, "loves the ocean"),
            Profile("f35", "female", 35, "loves the ocean"),
            Profile("m25", "male", 25, "loves the ocean"));
        _gemini.ParserReplyText = ParserJson(gender: "female", maxAge: 30, semantic: "loves the ocean");

        var result = await svc.GetAiMatchesAsync(Search("a woman under 30 who loves the ocean"));

        Assert.Equal(["f25"], result.Items.Select(m => m.Id));
    }

    [Fact]
    public async Task Search_FallsBackToUiFilters_WhenAiLeavesThemBlank()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("m40", "male", 40, "loves the ocean"),
            Profile("m60", "male", 60, "loves the ocean"),
            Profile("f40", "female", 40, "loves the ocean"));
        _gemini.ParserReplyText = ParserJson(semantic: "loves the ocean");

        var p = Search("someone who loves the ocean");
        p.Gender = "male"; p.MinAge = 35; p.MaxAge = 50;
        var result = await svc.GetAiMatchesAsync(p);

        Assert.Equal(["m40"], result.Items.Select(m => m.Id));
    }

    [Fact]
    public async Task Search_AiFiltersOverrideUiFilters()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("m30", "male", 30, "ocean"),
            Profile("f30", "female", 30, "ocean"));
        _gemini.ParserReplyText = ParserJson(gender: "female", semantic: "ocean");

        var p = Search("a woman who loves the ocean");
        p.Gender = "male"; // UI says male, the typed request says woman: the typed request wins
        var result = await svc.GetAiMatchesAsync(p);

        Assert.Equal(["f30"], result.Items.Select(m => m.Id));
    }

    [Fact]
    public async Task Search_NeverReturnsTheSearchersOwnProfile()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("me", "male", 30, "Scuba diving by the ocean"),
            Profile("other", "male", 30, "Scuba diving by the ocean"));
        _gemini.ParserReplyText = ParserJson(semantic: "scuba diving");

        var result = await svc.GetAiMatchesAsync(Search("scuba diving", currentMemberId: "me"));

        Assert.DoesNotContain(result.Items, m => m.Id == "me");
        Assert.Contains(result.Items, m => m.Id == "other");
    }

    // ---------------- Intent parser robustness ----------------

    [Fact]
    public async Task Parser_ReplyWrappedInMarkdownFences_IsStillUnderstood()
    {
        var svc = CreateService();
        await SeedAsync(svc,
            Profile("m", "male", 30, "ocean"),
            Profile("f", "female", 30, "ocean"));
        _gemini.ParserReplyText = "```json\n" + ParserJson(gender: "female", semantic: "ocean") + "\n```";

        var result = await svc.GetAiMatchesAsync(Search("a woman who loves the ocean"));

        Assert.Equal(["f"], result.Items.Select(m => m.Id));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, null)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null)]
    [InlineData(HttpStatusCode.OK, "sorry, I can't help with that")]
    [InlineData(HttpStatusCode.OK, "")]
    public async Task Parser_Failure_FallsBackToSearchingTheWholePrompt(HttpStatusCode status, string? reply)
    {
        var svc = CreateService();
        await SeedAsync(svc, Profile("diver", "male", 30, "Scuba diving by the ocean"));
        _gemini.Requests.Clear();
        _gemini.ParserStatus = status;
        _gemini.ParserReplyText = reply;
        const string prompt = "someone who loves scuba diving";

        var result = await svc.GetAiMatchesAsync(Search(prompt));

        Assert.Equal(prompt, Assert.Single(_gemini.EmbeddedTexts));
        Assert.Equal("diver", Assert.Single(result.Items).Id);
    }

    // ---------------- Embedding failures ----------------

    [Fact]
    public async Task Embedding_Failure_ThrowsHttpRequestException_SoControllerReturns502()
    {
        var svc = CreateService();
        _gemini.ParserReplyText = ParserJson(semantic: "ocean");
        _gemini.EmbedStatus = HttpStatusCode.TooManyRequests;

        await Assert.ThrowsAsync<HttpRequestException>(() => svc.GetAiMatchesAsync(Search("ocean")));
    }

    [Fact]
    public async Task Embedding_MissingApiKey_Throws()
    {
        var svc = CreateService(apiKey: null);

        var ex = await Assert.ThrowsAsync<Exception>(() => svc.UpsertProfileVectorAsync(Profile("x", "male", 30, "bio")));
        Assert.Contains("API Key missing", ex.Message);
    }

    // ---------------- API key handling ----------------

    [Fact]
    public async Task ApiKey_IsSentInHeader_AndNeverInTheUrl()
    {
        var svc = CreateService();
        await SeedAsync(svc, Profile("a", "male", 30, "ocean"));
        _gemini.ParserReplyText = ParserJson(semantic: "ocean");
        await svc.GetAiMatchesAsync(Search("ocean"));

        Assert.NotEmpty(_gemini.Requests);
        Assert.Contains(_gemini.Requests, r => r.Uri.AbsolutePath.EndsWith(":generateContent"));
        Assert.Contains(_gemini.Requests, r => r.Uri.AbsolutePath.EndsWith(":embedContent"));
        Assert.All(_gemini.Requests, r =>
        {
            Assert.Equal(ApiKey, r.Headers["x-goog-api-key"]);
            Assert.DoesNotContain("key=", r.Uri.Query);
            Assert.DoesNotContain(ApiKey, r.Uri.ToString());
        });
    }

    // ---------------- Indexing ----------------

    [Fact]
    public async Task Upsert_SameMemberTwice_UpdatesOnePointInsteadOfDuplicating()
    {
        var svc = CreateService();
        await svc.UpsertProfileVectorAsync(Profile("todd", "male", 36, "placeholder bio", city: "Cliff"));
        await svc.UpsertProfileVectorAsync(Profile("todd", "male", 36, "Scuba diving instructor", city: "Dhaka"));

        Assert.Equal(1ul, await Qdrant.CountAsync(Collection));
        var point = await GetPointAsync("todd");
        Assert.Equal("Dhaka", point.Payload["city"].StringValue);
    }

    [Fact]
    public async Task Upsert_CreatesCollectionWith3072CosineVectors()
    {
        var svc = CreateService();
        await svc.UpsertProfileVectorAsync(Profile("a", "male", 30, "bio"));

        var info = await Qdrant.GetCollectionInfoAsync(Collection);
        var vectors = info.Config.Params.VectorsConfig.Params;
        Assert.Equal(3072ul, vectors.Size);
        Assert.Equal(Distance.Cosine, vectors.Distance);
    }

    [Fact]
    public async Task UpdateProfilePhoto_ChangesOnlyTheImageUrl()
    {
        var svc = CreateService();
        await svc.UpsertProfileVectorAsync(Profile("lisa", "female", 40, "ocean", city: "Greenbush"));
        var before = await GetPointAsync("lisa");
        _gemini.Requests.Clear();

        await svc.UpdateProfilePhotoAsync("lisa", "https://img/new.jpg");

        var after = await GetPointAsync("lisa");
        Assert.Empty(_gemini.Requests); // no AI call for a photo change
        Assert.Equal("https://img/new.jpg", after.Payload["imageUrl"].StringValue);
        Assert.Equal("Greenbush", after.Payload["city"].StringValue);
        Assert.Equal(40, after.Payload["age"].IntegerValue);
        Assert.Equal(before.Vectors.Vector.Data, after.Vectors.Vector.Data);
    }

    [Fact]
    public async Task Search_MapsStoredLabelsBackOntoMembers()
    {
        var svc = CreateService();
        await svc.UpsertProfileVectorAsync(Profile("todd", "male", 36, "ocean", city: "Cliff"));
        _gemini.ParserReplyText = ParserJson(semantic: "ocean");

        var m = Assert.Single((await svc.GetAiMatchesAsync(Search("ocean"))).Items);

        Assert.Equal(("todd", "male", "Cliff", "Bangladesh", "https://img/todd.jpg"), (m.Id, m.Gender, m.City, m.Country, m.ImageUrl));
        Assert.Equal(36, DateTime.UtcNow.Year - m.DateOfBirth.Year);
    }

    [Fact]
    public async Task Search_PagesThroughResults()
    {
        var svc = CreateService();
        // p0 is pure "ocean"; each next profile adds one more off-topic hobby, so it is slightly
        // further away. Distinct distances give a well-defined order (exact ties have no defined order).
        string[] extras = ["", "hiking", "hiking mountain", "hiking mountain trail", "hiking mountain trail outdoors"];
        for (var i = 0; i < extras.Length; i++)
            await svc.UpsertProfileVectorAsync(Profile($"p{i}", "male", 30, $"ocean {extras[i]}"));
        _gemini.ParserReplyText = ParserJson(semantic: "ocean");

        async Task<IEnumerable<string>> Page(int n) =>
            (await svc.GetAiMatchesAsync(new MemberParams { Prompt = "ocean", CurrentMemberId = "x", PageNumber = n, PageSize = 2 }))
            .Items.Select(m => m.Id);

        Assert.Equal(["p0", "p1"], await Page(1));
        Assert.Equal(["p2", "p3"], await Page(2));
        Assert.Equal(["p4"], await Page(3));
    }

    private async Task<RetrievedPoint> GetPointAsync(string userId)
    {
        var points = await Qdrant.ScrollAsync(Collection,
            filter: Conditions.MatchKeyword("userId", userId), limit: 1,
            payloadSelector: true, vectorsSelector: true);
        return Assert.Single(points.Result);
    }
}
