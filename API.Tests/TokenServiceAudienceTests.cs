using System.IdentityModel.Tokens.Jwt;
using System.Text;
using API.Helpers;
using API.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace API.Tests;

// Login tokens and Google external-registration tokens share one signing key ("TokenKey").
// These tests prove the issuer/audience checks keep them from being used in place of each other.
public class TokenServiceAudienceTests
{
    private static readonly string Key = new('k', 64);

    // UserManager is only needed by CreateToken (roles), not by the external-registration methods.
    private static TokenService Service() =>
        new(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["TokenKey"] = Key })
                .Build(),
            null!);

    // Same rules as the JwtBearer setup in Program.cs
    private static TokenValidationParameters LoginPipelineParameters() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
        ValidateIssuer = true,
        ValidIssuer = AuthTokenConstants.Issuer,
        ValidateAudience = true,
        ValidAudience = AuthTokenConstants.AccessAudience,
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    private static string SignToken(string? issuer, string? audience) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity(),
            Expires = DateTime.UtcNow.AddMinutes(5),
            Issuer = issuer,
            Audience = audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha512Signature)
        }));

    [Fact]
    public void External_registration_token_round_trips()
    {
        var service = Service();
        var token = service.GenerateExternalRegistrationToken("a@b.com", "Google", "123");

        var principal = service.ValidateExternalRegistrationToken(token);

        Assert.NotNull(principal);
    }

    [Fact]
    public void External_registration_token_is_rejected_as_a_login_token()
    {
        var token = Service().GenerateExternalRegistrationToken("a@b.com", "Google", "123");

        Assert.Throws<SecurityTokenInvalidAudienceException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(token, LoginPipelineParameters(), out _));
    }

    [Fact]
    public void Login_token_is_rejected_as_an_external_registration_token()
    {
        var loginToken = SignToken(AuthTokenConstants.Issuer, AuthTokenConstants.AccessAudience);

        Assert.Null(Service().ValidateExternalRegistrationToken(loginToken));
    }

    [Fact]
    public void Old_token_without_issuer_or_audience_is_rejected()
    {
        var oldStyleToken = SignToken(issuer: null, audience: null);

        Assert.ThrowsAny<SecurityTokenException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(oldStyleToken, LoginPipelineParameters(), out _));
    }
}
