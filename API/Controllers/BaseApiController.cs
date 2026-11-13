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

            var isLocalhost = Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                Expires = DateTime.UtcNow.AddDays(7)
            };

            if (isLocalhost)
            {
                cookieOptions.SameSite = SameSiteMode.None;
            }
            else
            {
                cookieOptions.SameSite = SameSiteMode.Strict;
                cookieOptions.Domain = ".matchmakingcloudnative.shop";
            }

            Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
        }
    }
}
