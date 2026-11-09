using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ServiceFilter(typeof(LogUserActivity))]
    [Route("api/[controller]")]
    [ApiController]
    public class BaseApiController : ControllerBase
    {
        protected void SetAccessTokenCookie(string token)
        {
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax, // Lax is recommended for OAuth redirects
                Domain = ".matchmakingcloudnative.shop", // Shares the cookie with api.matchmakingcloudnative.shop
                Expires = DateTime.UtcNow.AddMinutes(7) // Match JWT Expiration
            };

            Response.Cookies.Append("AccessToken", token, cookieOptions);
        }
        // Add this protected method here so all child controllers can use it
        protected async Task SetRefreshToken(
             AppUser user,
             ITokenService tokenService,
             UserManager<AppUser> userManager)
        {
            // 1. Move the current token to the "Grace Period" slot
            if (!string.IsNullOrEmpty(user.RefreshToken))
            {
                user.PreviousRefreshToken = user.RefreshToken;
                user.PreviousRefreshTokenExpiry = DateTime.UtcNow.AddSeconds(60);
            }

            // 2. Generate the new active token
            var refreshToken = tokenService.GenerateRefreshToken();
            user.RefreshToken = refreshToken;
            user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);

            await userManager.UpdateAsync(user);

            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(7)
            };

            Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
        }
    }
}
