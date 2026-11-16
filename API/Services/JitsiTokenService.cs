using System.Text;
using API.Helpers;
using API.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace API.Services
{
    /// <summary>
    /// Signs the JWT that Jitsi's Prosody checks before letting someone into a room.
    /// The "room" claim pins the token to a single call, so a token can't be reused
    /// to open other rooms or to run meetings on our server.
    /// </summary>
    public class JitsiTokenService(IOptions<JitsiSettings> options, TimeProvider time) : IJitsiTokenService
    {
        private readonly JitsiSettings settings = options.Value;

        public string? CreateRoomToken(string roomName, string userId, string displayName, string? avatarUrl)
        {
            if (string.IsNullOrWhiteSpace(settings.AppSecret)) return null;

            var key = Encoding.UTF8.GetBytes(settings.AppSecret);
            if (key.Length < 32)
                throw new InvalidOperationException("Jitsi:AppSecret must be at least 32 characters.");

            var now = time.GetUtcNow().UtcDateTime;
            var user = new Dictionary<string, object> { ["id"] = userId, ["name"] = displayName };
            if (!string.IsNullOrEmpty(avatarUrl)) user["avatar"] = avatarUrl;

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = settings.AppId,
                Audience = settings.Audience,
                IssuedAt = now,
                NotBefore = now.AddSeconds(-30), // small allowance for clock drift between containers
                Expires = now.AddMinutes(settings.TokenLifetimeMinutes),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "*",
                    ["room"] = roomName,
                    ["context"] = new Dictionary<string, object> { ["user"] = user }
                },
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key),
                    SecurityAlgorithms.HmacSha256) // Prosody's token module expects HS256
            };

            return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
        }
    }
}
