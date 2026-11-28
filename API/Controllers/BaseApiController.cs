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
            var isLocalhost = Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                Expires = DateTime.UtcNow.AddMinutes(7)
            };

            if (isLocalhost)
            {
                cookieOptions.SameSite = SameSiteMode.None;
            }
            else
            {
                cookieOptions.SameSite = SameSiteMode.Lax;
                cookieOptions.Domain = ".matchmakingcloudnative.shop";
            }

            Response.Cookies.Append("AccessToken", token, cookieOptions);
        }

        protected async Task SetRefreshToken(
             AppUser user,
             ITokenService tokenService,
             UserManager<AppUser> userManager)
        {
            if (!string.IsNullOrEmpty(user.RefreshToken))
            {
                user.PreviousRefreshToken = user.RefreshToken;
                user.PreviousRefreshTokenExpiry = DateTime.UtcNow.AddSeconds(60);
            }

            var refreshToken = tokenService.GenerateRefreshToken();
            user.RefreshToken = refreshToken;
            user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);

            await userManager.UpdateAsync(user);

            AppendRefreshTokenCookie(refreshToken, user.RefreshTokenExpiry.Value);
        }

        // The ONE place the refreshToken cookie is written, so every path uses the same Domain/SameSite.
        // (The grace-period path used to write it without Domain, which created a second, host-only
        // "refreshToken" cookie next to the ".matchmakingcloudnative.shop" one.)
        protected void AppendRefreshTokenCookie(string refreshToken, DateTime expires)
        {
            var isLocalhost = Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                Expires = expires
            };

            if (isLocalhost)
            {
                cookieOptions.SameSite = SameSiteMode.None;
            }
            else
            {
                cookieOptions.SameSite = SameSiteMode.Strict;
                cookieOptions.Domain = ".matchmakingcloudnative.shop";

                // Clean up a stray host-only copy left by the old grace-period code (no Domain = host-only).
                DeleteHostOnlyRefreshTokenCookie();
            }

            Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
        }

        // Removes the host-only "refreshToken" cookie (the one WITHOUT a Domain) in production.
        protected void DeleteHostOnlyRefreshTokenCookie()
        {
            Response.Cookies.Delete("refreshToken", new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict
            });
        }
    }
}
