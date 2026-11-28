using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace API.Services;

public class TokenService(IConfiguration config, UserManager<AppUser> userManager) : ITokenService
{
    public async Task<string> CreateToken(AppUser user)
    {
        var tokenKey = config["TokenKey"] ?? throw new KeyNotFoundException("Token key is missing in configuration.");

        if (tokenKey.Length < 64)
            throw new Exception("Token key must be at least 64 characters long for security reasons.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey));
        var claims = new List<Claim>
        {
           new(ClaimTypes.Email, user.Email!),
           new(ClaimTypes.NameIdentifier,user.Id),
           new("displayName", user.DisplayName),
           new("imageUrl", user.ImageUrl ?? string.Empty),
           // ADD THESE TWO CUSTOM CLAIMS:
           new Claim("twoFactorEnabled", user.TwoFactorEnabled.ToString().ToLower()),
           new Claim("isVideoCallEnabled", (user.Member?.IsVideoCallEnabled ?? false).ToString().ToLower())
        };

        var roles = await userManager.GetRolesAsync(user);
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));



        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha512Signature);

        var tokendescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(7),
            Issuer = AuthTokenConstants.Issuer,
            Audience = AuthTokenConstants.AccessAudience,
            SigningCredentials = creds
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokendescriptor);
        return tokenHandler.WriteToken(token);
        /*
        This method creates a JSON Web Token (JWT) for a given user. It first retrieves the secret key from configuration and ensures it’s at least 64 characters long for security. Then it converts that key into a symmetric security key used to sign the token. Next, it defines a set of claims — in this case, the user’s email and ID — which represent the user’s identity inside the token. Using these claims and the signing key, it builds a `SecurityTokenDescriptor` specifying the token’s contents, expiration time (7 days), and signing credentials. Finally, a `JwtSecurityTokenHandler` generates the token based on that descriptor and returns it as a signed JWT string that clients can use for authentication.
        */
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }

    // TokenService.cs
    public string GenerateExternalRegistrationToken(string email, string provider, string providerKey)
    {
        var tokenKey = config["TokenKey"] ?? throw new KeyNotFoundException("Token key is missing in configuration.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey));

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Email, email),
            new Claim("Provider", provider),
            new Claim("ProviderKey", providerKey)
        };

        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha512Signature);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(30), // Valid for 30 mins to complete profile
            Issuer = AuthTokenConstants.Issuer,
            // Its own audience, so the login pipeline (which expects AccessAudience) rejects it
            Audience = AuthTokenConstants.ExternalRegistrationAudience,
            SigningCredentials = creds
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    public ClaimsPrincipal? ValidateExternalRegistrationToken(string token)
    {
        var tokenKey = config["TokenKey"] ?? throw new KeyNotFoundException("Token key is missing in configuration.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey));

        var tokenHandler = new JwtSecurityTokenHandler();

        try
        {
            tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = true,
                ValidIssuer = AuthTokenConstants.Issuer,
                ValidateAudience = true,
                // Only external-registration tokens: a normal login token is refused here
                ValidAudience = AuthTokenConstants.ExternalRegistrationAudience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out SecurityToken validatedToken);

            return new ClaimsPrincipal(new ClaimsIdentity(((JwtSecurityToken)validatedToken).Claims));
        }
        catch
        {
            // If the token is expired, tampered with, or invalid, it falls here
            return null;
        }
    }
}
