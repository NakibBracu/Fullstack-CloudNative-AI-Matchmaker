using System.Text;
using System.Text.Json;
using API.Helpers;
using API.Services;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace API.Tests;

public class JitsiTokenServiceTests
{
    private const string Secret = "test-secret-that-is-definitely-longer-than-32-bytes";

    private static JitsiTokenService Service(string secret = Secret) =>
        new(Options.Create(new JitsiSettings { AppId = "matchmaking", AppSecret = secret, Audience = "jitsi" }),
            TimeProvider.System);

    [Fact]
    public void No_secret_means_no_token()
    {
        Assert.Null(Service("").CreateRoomToken("room", "u1", "Alice", null));
    }

    [Fact]
    public void Short_secret_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => Service("too-short").CreateRoomToken("room", "u1", "A", null));
    }

    [Fact]
    public async Task Token_is_HS256_signed_and_pinned_to_one_room()
    {
        var token = Service().CreateRoomToken("matchmakingcallabc123", "u1", "Alice", "https://img/a.png")!;

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
            ValidIssuer = "matchmaking",
            ValidAudience = "jitsi",
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        });
        Assert.True(result.IsValid, result.Exception?.Message);

        var jwt = new JsonWebToken(token);
        Assert.Equal("matchmakingcallabc123", jwt.GetClaim("room").Value);
        Assert.Equal("*", jwt.GetClaim("sub").Value);
        Assert.True(jwt.ValidTo > DateTime.UtcNow.AddHours(1));

        // Prosody reads the display name from context.user, which must be a JSON object.
        var payload = JsonDocument.Parse(Base64UrlEncoder.Decode(jwt.EncodedPayload)).RootElement;
        var user = payload.GetProperty("context").GetProperty("user");
        Assert.Equal("u1", user.GetProperty("id").GetString());
        Assert.Equal("Alice", user.GetProperty("name").GetString());
        Assert.Equal("https://img/a.png", user.GetProperty("avatar").GetString());
    }
}
