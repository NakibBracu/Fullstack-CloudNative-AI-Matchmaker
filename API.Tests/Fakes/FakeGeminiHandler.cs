using System.Net;
using System.Text;
using System.Text.Json;

namespace API.Tests.Fakes;

/// <summary>
/// Stands in for Google's Gemini API so tests never call the real service.
/// - ":generateContent" (intent parser) returns <see cref="ParserReplyText"/> or <see cref="ParserStatus"/>.
/// - ":embedContent" returns a predictable vector built from keywords in the text,
///   so "ocean" texts land near other "ocean" texts and far from "gaming" texts.
/// Every request is recorded so tests can inspect URLs, headers and bodies.
/// </summary>
public sealed class FakeGeminiHandler : HttpMessageHandler
{
    public const int Dimensions = 3072;

    // Each topic owns one dimension of the vector.
    private static readonly (int Dim, string[] Words)[] Topics =
    [
        (0, ["ocean", "scuba", "diving", "sea", "beach"]),
        (1, ["hiking", "mountain", "trail", "outdoors"]),
        (2, ["gaming", "video games", "console"]),
        (3, ["cooking", "chef", "baking"]),
    ];

    public string? ParserReplyText { get; set; }
    public HttpStatusCode ParserStatus { get; set; } = HttpStatusCode.OK;
    public HttpStatusCode EmbedStatus { get; set; } = HttpStatusCode.OK;

    public List<RecordedRequest> Requests { get; } = [];

    public IEnumerable<string> EmbeddedTexts =>
        Requests.Where(r => r.Uri.AbsolutePath.EndsWith(":embedContent")).Select(r => ExtractText(r.Body));

    public static float[] Embed(string text)
    {
        var v = new float[Dimensions];
        var lower = text.ToLowerInvariant();
        foreach (var (dim, words) in Topics)
            v[dim] = words.Count(lower.Contains);
        v[Dimensions - 1] = 0.05f; // keeps every vector non-zero
        return v;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Requests.Add(new RecordedRequest(
            request.RequestUri!,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase),
            body));

        var path = request.RequestUri!.AbsolutePath;

        if (path.EndsWith(":generateContent"))
        {
            if (ParserStatus != HttpStatusCode.OK)
                return new HttpResponseMessage(ParserStatus) { Content = new StringContent("{\"error\":\"parser down\"}") };

            var reply = new { candidates = new[] { new { content = new { parts = new[] { new { text = ParserReplyText ?? "" } } } } } };
            return Json(reply);
        }

        if (path.EndsWith(":embedContent"))
        {
            if (EmbedStatus != HttpStatusCode.OK)
                return new HttpResponseMessage(EmbedStatus) { Content = new StringContent("{\"error\":\"embed down\"}") };

            return Json(new { embedding = new { values = Embed(ExtractText(body)) } });
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static string ExtractText(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var contentEl = root.TryGetProperty("content", out var c) ? c : root.GetProperty("contents")[0];
        return contentEl.GetProperty("parts")[0].GetProperty("text").GetString() ?? "";
    }

    private static HttpResponseMessage Json(object o) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json") };

    public sealed record RecordedRequest(Uri Uri, IReadOnlyDictionary<string, string> Headers, string Body);
}
