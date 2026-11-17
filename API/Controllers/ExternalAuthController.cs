using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Interfaces;
using API.Jobs;
using API.Metrics;
using API.Services;
using Hangfire;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ExternalAuthController(SignInManager<AppUser> _signInManager,
        UserManager<AppUser> _userManager,
        ITokenService _tokenService,
        IConfiguration _config,
        AccountMetrics accountMetrics,
        IBackgroundJobClient backgroundJobClient) : BaseApiController
    {
        // 1. Frontend directs user here (e.g., `<a href="/api/account/external-login">`)
        [HttpGet("external-login")]
        public IActionResult ExternalLogin([FromQuery] string provider = "Google")
        {
            var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "ExternalAuth");
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return Challenge(properties, provider);
        }

        // 2. Google redirects the browser back here
        [HttpGet("external-callback")]
        public async Task<IActionResult> ExternalLoginCallback()
        {
            var frontendUrl = _config["FrontendUrl"] ?? throw new InvalidOperationException("FrontendUrl missing");

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
                return Redirect($"{frontendUrl}/login?error=ExternalAuthFailed");

            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(email))
                return Redirect($"{frontendUrl}/login?error=EmailMissing");

            // Check if provider key exists
            var user = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);

            if (user == null)
            {
                // Check if email already exists in our system
                user = await _userManager.FindByEmailAsync(email);
                if (user != null)
                {
                    // Link account
                    var linkResult = await _userManager.AddLoginAsync(user, info);
                    if (!linkResult.Succeeded)
                        return Redirect($"{frontendUrl}/login?error=AccountLinkingFailed");
                }
                else
                {
                    // COMPLETELY NEW USER: Redirect to frontend profile completion form
                    var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
                    var tempToken = _tokenService.GenerateExternalRegistrationToken(email, info.LoginProvider, info.ProviderKey);

                    return Redirect($"{frontendUrl}/register/external" +
                                    $"?email={Uri.EscapeDataString(email)}" +
                                    $"&name={Uri.EscapeDataString(name)}" +
                                    $"&token={Uri.EscapeDataString(tempToken)}");
                }
            }

            // REPLACE IT WITH THIS:
            var userWithMember = await _userManager.Users
                .Include(x => x.Member)
                .SingleOrDefaultAsync(x => x.Id == user.Id);

            var accessToken = await _tokenService.CreateToken(userWithMember ?? user);
            await SetRefreshToken(userWithMember ?? user, _tokenService, _userManager);

            // NEW: Set the cookie
            SetAccessTokenCookie(accessToken);

            // CHANGED: Remove token from the redirect URL
            return Redirect($"{frontendUrl}/login-success");
        }

        // 3. Frontend submits the completed form here
        [HttpPost("external-register")]
        public async Task<ActionResult> ExternalRegister(ExternalRegisterDto dto)
        {
            // 1. Verify Temp Token Claims
            var claimsPrincipal = _tokenService.ValidateExternalRegistrationToken(dto.TempToken);
            if (claimsPrincipal == null) return Unauthorized(new { message = "Registration session expired." });

            var verifiedEmail = claimsPrincipal.FindFirstValue(ClaimTypes.Email)
                                ?? claimsPrincipal.FindFirstValue("email");

            var provider = claimsPrincipal.FindFirstValue("Provider")
                           ?? claimsPrincipal.FindFirstValue("provider");

            var providerKey = claimsPrincipal.FindFirstValue("ProviderKey")
                              ?? claimsPrincipal.FindFirstValue("providerKey");

            if (verifiedEmail == null || provider == null || providerKey == null)
                return Unauthorized(new { message = "Invalid token payload." });

            if (verifiedEmail != dto.Email)
                return BadRequest(new { message = "Email mismatch." });

            // 2. Create User and Member (Without Password)
            var user = new AppUser
            {
                Email = verifiedEmail,
                UserName = verifiedEmail,
                DisplayName = dto.DisplayName,
                EmailConfirmed = true, // Trusted from Google
                Member = new Member
                {
                    DisplayName = dto.DisplayName,
                    Gender = dto.Gender,
                    City = dto.City,
                    Country = dto.Country,
                    DateOfBirth = dto.DateOfBirth,
                    // Without these, Google signups were stored as 0001-01-01 ("member since year 1").
                    Created = DateTime.UtcNow,
                    LastActive = DateTime.UtcNow
                }
            };

            var result = await _userManager.CreateAsync(user);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors) ModelState.AddModelError("identity", error.Description);
                return ValidationProblem();
            }

            await _userManager.AddToRoleAsync(user, "Member");

            // Add the new user's email to the Bloom filter (Hangfire retries if Redis is down).
            // Without this, Google users would be told "no account" on forgot-password until the next API restart.
            backgroundJobClient.Enqueue<BloomFilterJob>(job => job.AddEmailAsync(verifiedEmail));

            // 3. Map to AspNetUserLogins
            var loginInfo = new UserLoginInfo(provider, providerKey, provider);
            await _userManager.AddLoginAsync(user, loginInfo);

            // 4. Trigger Domain Jobs
            backgroundJobClient.Enqueue<ProfileIndexingJob>(
                job => job.IndexUserProfileAsync(new CreateProfileVectorDto
                {
                    UserId = user.Id,
                    DisplayName = user.Member.DisplayName,
                    Gender = user.Member.Gender,
                    Age = user.Member.DateOfBirth.CalculateAge(), // Clean one-line conversion
                    City = user.Member.City,
                    Country = user.Member.Country,
                    Description = string.Empty, // Default empty bio for new signups
                    ImageUrl = null
                }));

            accountMetrics.MemberRegistered(user.Member.Gender);


            // 5. Generate and return final auth token
            var accessToken = await _tokenService.CreateToken(user); // Use your existing method
            var roles = await _userManager.GetRolesAsync(user);
            // CHANGED: Return the exact shape the Angular User type expects
            await SetRefreshToken(user, _tokenService, _userManager);

            var userDto = await user.ToDto(_tokenService,_userManager);

            // NEW: Set the cookie and nullify the token in the JSON response
            SetAccessTokenCookie(userDto.Token);
            userDto.Token = string.Empty;

            return Ok(userDto);
        }
    }
}
