using API.DTOs;
using API.DTOs.MFA;
using API.Entities;
using API.Enums;
using API.Extensions;
using API.Filters;
using API.Helpers;
using API.Interfaces;
using API.Jobs;
using API.Metrics;
using Hangfire;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace API.Controllers
{

    public class AccountController(UserManager<AppUser> userManager,
        ITokenService tokenService,
        ILogger<AccountController> logger,
        AccountMetrics accountMetrics,
        IBackgroundJobClient backgroundJobClient,
        IConfiguration configuration,
        IRecaptchaService recaptchaService,
        IRiskAssessmentService riskService,
        IUnitOfWork unitOfWork,
        IOtpService otpService,
        IUserBloomService bloomService
        ) : BaseApiController
    {
        //     [HttpPost("register")]
        //     public async Task<ActionResult<UserDto>> Register(RegisterDto registerDto)
        //     {


        //         var user = new AppUser
        //         {
        //             Email = registerDto.Email,
        //             DisplayName = registerDto.DisplayName,
        //             UserName = registerDto.Email,
        //             Member = new Member
        //             {
        //                 DisplayName = registerDto.DisplayName,
        //                 Gender = registerDto.Gender,
        //                 City = registerDto.City,
        //                 Country = registerDto.Country,
        //                 DateOfBirth = registerDto.DateOfBirth
        //             }
        //         };

        //         var result = await userManager.CreateAsync(user, registerDto.Password);

        //         if (!result.Succeeded)
        //         {
        //             foreach (var error in result.Errors)
        //             {
        //                 ModelState.AddModelError("identity", error.Description);
        //             }

        //             return ValidationProblem();
        //         }

        //         var roleResult = await userManager.AddToRoleAsync(user, "Member");

        //         if (!roleResult.Succeeded)
        //         {
        //             foreach (var error in roleResult.Errors)
        //             {
        //                 ModelState.AddModelError("identity", error.Description);
        //             }

        //             return ValidationProblem();
        //         }

        //         var confirmationToken =
        // await userManager.GenerateEmailConfirmationTokenAsync(user);

        //         var frontendUrl =
        //             configuration["FrontendUrl"]
        //             ?? throw new InvalidOperationException(
        //                 "FrontendUrl is not configured.");

        //         var confirmationLink =
        //             $"{frontendUrl}/#/account/confirm-email" +
        //             $"?userId={Uri.EscapeDataString(user.Id)}" +
        //             $"&token={Uri.EscapeDataString(confirmationToken)}";

        //         backgroundJobClient.Enqueue<RegistrationEmailJob>(
        //             job => job.SendConfirmationEmailAsync(
        //                 user.Email!,
        //                 user.DisplayName,
        //                 confirmationLink));

        //         // await SetRefreshToken(user); //set refresh token in the user's record and as a secure cookie in the response
        //         // Member was successfully registered
        //         accountMetrics.MemberRegistered(user.Member.Gender);//use custom metric
        //                                                             //return await user.ToDto(tokenService);//call extension method to convert AppUser to UserDto
        //         return Ok(new
        //         {
        //             message = "Registration successful. Please check your email to confirm your account."
        //         });
        //     }

        [HttpGet("check-email")]
        [EnableRateLimiting("EmailCheckPolicy")] // Crucial for protecting this specific endpoint
        public async Task<IActionResult> CheckEmailAvailability([FromQuery] string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { message = "Email is required." });
            }

            string normalizedEmail = email.ToLowerInvariant();

            // 1. Fast Path: Bloom Filter Check (Microseconds)
            bool mightExist = await bloomService.MightContainAsync(normalizedEmail);

            if (!mightExist)
            {
                return Ok(new { isAvailable = true });
            }

            // 2. Slow Path: Bloom says it MIGHT exist (or Redis is down).
            var existingUser = await userManager.FindByEmailAsync(normalizedEmail);

            return Ok(new { isAvailable = existingUser == null });
        }

        [HttpPost("register")]
        [EnableRateLimiting("RegisterPolicy")]
        [Idempotent]
        public async Task<ActionResult> Register(RegisterDto registerDto)
        {
            // Verify CAPTCHA
            var captchaValid = await recaptchaService.VerifyAsync(
                registerDto.RecaptchaToken);

            if (!captchaValid)
            {
                return BadRequest(new
                {
                    message = "reCAPTCHA verification failed. Please try again."
                });
            }

            // --- ADDITION 1: Fast Fail with Bloom Filter ---
            string normalizedEmail = registerDto.Email.ToLowerInvariant();
            bool mightExist = await bloomService.MightContainAsync(normalizedEmail);

            if (mightExist)
            {
                // Bloom says yes (or Redis is down). Verify with ASP.NET Core Identity.
                var existingUser = await userManager.FindByEmailAsync(normalizedEmail);
                if (existingUser != null)
                {
                    ModelState.AddModelError("Email", "Email is already registered.");
                    return ValidationProblem();
                }
            }
            // -----------------------------------------------

            var user = new AppUser
            {
                Email = registerDto.Email,
                DisplayName = registerDto.DisplayName,
                UserName = registerDto.Email,
                Member = new Member
                {
                    DisplayName = registerDto.DisplayName,
                    Gender = registerDto.Gender,
                    City = registerDto.City,
                    Country = registerDto.Country,
                    DateOfBirth = registerDto.DateOfBirth,
                    Created = DateTime.UtcNow,
                    LastActive = DateTime.UtcNow
                }
            };

            var result = await userManager.CreateAsync(user, registerDto.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("identity", error.Description);
                }

                return ValidationProblem();
            }

            var roleResult = await userManager.AddToRoleAsync(user, "Member");

            if (!roleResult.Succeeded)
            {
                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError("identity", error.Description);
                }

                return ValidationProblem();
            }

            var confirmationToken =
                await userManager.GenerateEmailConfirmationTokenAsync(user);

            var frontendUrl =
                configuration["FrontendUrl"]
                ?? throw new InvalidOperationException(
                    "FrontendUrl is not configured.");

            var confirmationLink =
                $"{frontendUrl}/account/confirm-email" +
                $"?userId={Uri.EscapeDataString(user.Id)}" +
                $"&token={Uri.EscapeDataString(confirmationToken)}";

            backgroundJobClient.Enqueue<RegistrationEmailJob>(
                job => job.SendConfirmationEmailAsync(
                    user.Email!,
                    user.DisplayName,
                    confirmationLink));

            // 2. Qdrant Vector Indexing Job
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

            // Add the new user's email to the Bloom filter (Hangfire retries if Redis is down)
            backgroundJobClient.Enqueue<BloomFilterJob>(job => job.AddEmailAsync(normalizedEmail));

            return Ok(new
            {
                message = "Registration successful. Please check your email to confirm your account."
            });
        }

        // [HttpPost("login")]
        // public async Task<ActionResult<UserDto>> Login(LoginDto loginDto)
        // {
        //     var user = await userManager.FindByEmailAsync(loginDto.Email);

        //     if (user == null) return Unauthorized("Invalid email address");

        //     var result = await userManager.CheckPasswordAsync(user, loginDto.Password);

        //     if (!result) return Unauthorized("Invalid password");

        //     await SetRefreshToken(user); //set refresh token in the user's record and as a secure cookie in the response

        //     return await user.ToDto(tokenService);
        // }

        [HttpPost("login")]
        [EnableRateLimiting("LoginPolicy")]
        [Idempotent]
        public async Task<ActionResult<UserDto>> Login(LoginDto loginDto)
        {
            var user = await userManager.Users
                .Include(x => x.Member)
                .SingleOrDefaultAsync(x => x.Email == loginDto.Email);

            if (user == null)
                return Unauthorized(new { message = "Invalid email address" });

            if (!user.EmailConfirmed)
            {
                return Unauthorized(new
                {
                    code = "EMAIL_NOT_CONFIRMED",
                    message = "Please confirm your email address before logging in."
                });
            }

            // --- 1. LOCKOUT CHECK (Before checking password) ---
            if (await userManager.IsLockedOutAsync(user))
            {
                return StatusCode(StatusCodes.Status423Locked, new
                {
                    message = "Account locked due to multiple failed login attempts. Please try again in 5 minutes.",
                    lockoutEnd = user.LockoutEnd
                });
            }

            // 2. CHECK PASSWORD
            var result = await userManager.CheckPasswordAsync(
                user,
                loginDto.Password);

            // --- 3. HANDLE INVALID PASSWORD & RECORD FAILURE ---
            if (!result)
            {
                await userManager.AccessFailedAsync(user);

                if (await userManager.IsLockedOutAsync(user))
                {
                    return StatusCode(StatusCodes.Status423Locked, new
                    {
                        message = "Account locked due to multiple failed login attempts. Please try again in 5 minutes.",
                        lockoutEnd = user.LockoutEnd
                    });
                }

                return Unauthorized(new { message = "Invalid password" });
            }

            // --- 4. SUCCESS: RESET FAILURE COUNT ---
            await userManager.ResetAccessFailedCountAsync(user);

            // --- 5. MFA RISK ASSESSMENT ---
            bool isSuspicious = await riskService.IsSuspiciousLoginAsync(user.Id, HttpContext);

            if (user.TwoFactorEnabled && !string.IsNullOrEmpty(user.PhoneNumber) && isSuspicious)
            {
                // step 0; first check if the user is rate limited for OTP requests
                bool isRateLimited = await otpService.IsRateLimitedAsync(user.Email!, OtpPurpose.MfaLogin);
                if (isRateLimited)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests,
                        new { Message = "Too many login attempts. Please wait 10 minutes." });
                }
                // 1. Call your existing GenerateOtpAsync method
                var (challengeId, plainOtp) = await otpService.GenerateOtpAsync(user.Email!, OtpPurpose.MfaLogin);

                // 2. FIRE AND FORGET: Hand off the SMS sending to Hangfire
                backgroundJobClient.Enqueue<MfaOtpSmsJob>(
                    job => job.SendMfaOtpSmsAsync(user.PhoneNumber, plainOtp, MfaAction.Login,user.Id));

                // 3. Return the ChallengeId to Angular so it can send it back during verification
                return Ok(new
                {
                    requiresMfa = true,
                    challengeId = challengeId,  // <--- CRITICAL: Pass this to frontend
                    email = user.Email,
                    message = "OTP sent to your registered mobile number."
                });
            }

            // --- 6. NORMAL LOGIN (No MFA required) ---
            await RecordSuccessfulLoginAsync(user.Id, wasMfaChallenged: false);

            await SetRefreshToken(user, tokenService, userManager);

            var userDto = await user.ToDto(tokenService, userManager);
            SetAccessTokenCookie(userDto.Token);
            userDto.Token = string.Empty; // Hide token from response body

            return userDto;
        }

        [Authorize]
        [HttpPost("change-password")]
        [Idempotent]
        public async Task<ActionResult> ChangePassword(ChangePasswordDto changePasswordDto)
        {
            var user = await userManager.GetUserAsync(User);

            if (user == null)
            {
                logger.LogWarning(
               "Password change attempted but user was not found.");
                return Unauthorized();
            }

            var result = await userManager.ChangePasswordAsync(
                user,
                changePasswordDto.CurrentPassword,
                changePasswordDto.NewPassword
            );

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("identity", error.Description);
                }
                logger.LogWarning(
                "Password change failed for user {UserId}.",
                user.Id);
                return ValidationProblem();
            }
            logger.LogInformation("Password change success for user {UserId}.",
                user.Id);
            return Ok(new { message = "Password changed successfully." });
        }


        [HttpPost("refresh-token")]
        public async Task<ActionResult<UserDto>> RefreshToken()
        {
            logger.LogInformation("RefreshToken action started");
            var refreshToken = Request.Cookies["refreshToken"];

            if (string.IsNullOrEmpty(refreshToken))
            {
                logger.LogWarning("RefreshToken failed: refresh token cookie was not found");
                return NoContent();
            }

            // 1. Check if the token matches the active token OR the previous token (grace period)
            var user = await userManager.Users
                            .Include(u => u.Member)
                            .FirstOrDefaultAsync(u =>
                                (u.RefreshToken == refreshToken && u.RefreshTokenExpiry > DateTime.UtcNow) ||
                                (u.PreviousRefreshToken == refreshToken && u.PreviousRefreshTokenExpiry > DateTime.UtcNow));

            if (user == null || !user.EmailConfirmed)
            {
                logger.LogWarning("RefreshToken failed: token was invalid or expired");
                return Unauthorized();
            }

            // 2. MULTI-TAB GRACE PERIOD CHECK
            if (user.PreviousRefreshToken == refreshToken)
            {
                // User has logged out since (RefreshToken cleared): the old token must not revive the session.
                if (string.IsNullOrEmpty(user.RefreshToken) || user.RefreshTokenExpiry is null)
                {
                    logger.LogWarning("Grace token used after logout for user {UserId}. Rejected.", user.Id);
                    return Unauthorized();
                }

                logger.LogInformation("Grace period token used for user {UserId}. Syncing tab.", user.Id);

                // Do NOT rotate the token again.
                // Just re-apply the currently active token to ensure this background tab's cookies are synced.
                // Same cookie settings as the normal path (Domain included), so no duplicate cookie is created.
                AppendRefreshTokenCookie(user.RefreshToken!, user.RefreshTokenExpiry!.Value);

                // Same as the normal path: token goes in the HttpOnly cookie, never in the response body.
                var graceUserDto = await user.ToDto(tokenService, userManager);
                SetAccessTokenCookie(graceUserDto.Token);
                graceUserDto.Token = string.Empty;

                return graceUserDto;
            }

            // 3. Normal flow: This is the first tab, so rotate the token
            logger.LogInformation("RefreshToken successful for user {UserId}", user.Id);

            await SetRefreshToken(user, tokenService, userManager);

            var normalUserDto = await user.ToDto(tokenService, userManager);
            SetAccessTokenCookie(normalUserDto.Token);
            normalUserDto.Token = string.Empty;

            return normalUserDto;
        }


        [HttpPost("logout")]
        public async Task<ActionResult> Logout()
        {
            var isLocalhost = Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

            // 1. Destroy the Refresh Token
            var refreshCookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
            };

            if (isLocalhost)
            {
                refreshCookieOptions.SameSite = SameSiteMode.None;
            }
            else
            {
                refreshCookieOptions.SameSite = SameSiteMode.Strict;
                refreshCookieOptions.Domain = ".matchmakingcloudnative.shop";
            }

            Response.Cookies.Delete("refreshToken", refreshCookieOptions);
            if (!isLocalhost) DeleteHostOnlyRefreshTokenCookie(); // also remove any stray host-only copy

            // 2. Destroy the Access Token
            var accessCookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
            };

            if (isLocalhost)
            {
                accessCookieOptions.SameSite = SameSiteMode.None;
            }
            else
            {
                accessCookieOptions.SameSite = SameSiteMode.Lax;
                accessCookieOptions.Domain = ".matchmakingcloudnative.shop";
            }

            Response.Cookies.Delete("AccessToken", accessCookieOptions);

            // 3. Clear the database record
            if (User.Identity?.IsAuthenticated == true)
            {
                await userManager.Users.Where(x => x.Id == User.GetMemberId())
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(u => u.RefreshToken, _ => null)
                    .SetProperty(u => u.RefreshTokenExpiry, _ => null)
                    // Also kill the 60 s grace token, so no tab can refresh after logout
                    .SetProperty(u => u.PreviousRefreshToken, _ => null)
                    .SetProperty(u => u.PreviousRefreshTokenExpiry, _ => null)
                );
            }

            return Ok();
        }

        [HttpPost("confirm-email")]
        [Idempotent]
        public async Task<ActionResult> ConfirmEmail(
    ConfirmEmailDto confirmEmailDto)
        {
            var user =
                await userManager.FindByIdAsync(
                    confirmEmailDto.UserId);

            if (user == null)
            {
                return BadRequest(new
                {
                    message = "Invalid email confirmation request."
                });
            }

            var result =
                await userManager.ConfirmEmailAsync(
                    user,
                    confirmEmailDto.Token);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        "identity",
                        error.Description);
                }

                return ValidationProblem();
            }

            logger.LogInformation(
                "Email confirmed successfully for user {UserId}.",
                user.Id);

            return Ok(new
            {
                message = "Email confirmed successfully."
            });
        }


        [HttpPost("resend-confirmation-email")]
        [Idempotent]
        public async Task<ActionResult> ResendConfirmationEmail(
               ResendConfirmationEmailDto dto)
        {
            var user = await userManager.FindByEmailAsync(dto.Email);

            if (user == null || user.EmailConfirmed)
            {
                return Ok(new
                {
                    message =
                        "If the account exists, a confirmation email will be sent."
                });
            }

            // Check 5-minute cooldown
            if (user.LastConfirmationEmailSentAt.HasValue)
            {
                var elapsed =
                    DateTime.UtcNow - user.LastConfirmationEmailSentAt.Value;

                if (elapsed < TimeSpan.FromMinutes(5))
                {
                    var remainingSeconds =
                        (int)Math.Ceiling(
                            (TimeSpan.FromMinutes(5) - elapsed).TotalSeconds);

                    return StatusCode(StatusCodes.Status429TooManyRequests, new
                    {
                        message =
                            "Please wait before requesting another confirmation email.",
                        remainingSeconds
                    });
                }
            }

            // Generate a NEW confirmation token
            var confirmationToken =
                await userManager.GenerateEmailConfirmationTokenAsync(user);

            var frontendUrl =
                configuration["FrontendUrl"]
                ?? throw new InvalidOperationException(
                    "FrontendUrl is not configured.");

            var confirmationLink =
                $"{frontendUrl}/account/confirm-email" +
                $"?userId={Uri.EscapeDataString(user.Id)}" +
                $"&token={Uri.EscapeDataString(confirmationToken)}";

            backgroundJobClient.Enqueue<RegistrationEmailJob>(
                job => job.SendConfirmationEmailAsync(
                    user.Email!,
                    user.DisplayName,
                    confirmationLink));

            user.LastConfirmationEmailSentAt = DateTime.UtcNow;

            await userManager.UpdateAsync(user);

            logger.LogInformation(
                "Confirmation email resent for user {UserId}.",
                user.Id);

            return Ok(new
            {
                message =
                    "If the account exists, a confirmation email will be sent."
            });
        }

        [HttpPost("reset-password")]
        [Idempotent]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto requestDto)
        {
            // 1. Fetch the user by email
            var user = await userManager.FindByEmailAsync(requestDto.Email);
            if (user == null)
            {
                // Return a generic error to avoid revealing if an email exists
                return BadRequest(new { Error = "Invalid request." });
            }

            // 2. Attempt to reset the password using the Identity token
            var result = await userManager.ResetPasswordAsync(user, requestDto.ResetToken, requestDto.NewPassword);

            if (result.Succeeded)
            {
                backgroundJobClient.Enqueue<PasswordResetSuccessEmailJob>(
            job => job.SendSuccessEmailAsync(
                user.Email!,
                user.DisplayName));
                return Ok(new { Message = "Password has been reset successfully." });
            }

            // 3. If it fails (e.g., token expired, password doesn't meet complexity requirements), return the errors
            var errors = result.Errors.Select(e => e.Description);
            return BadRequest(new { Error = "Failed to reset password.", Details = errors });
        }

        [HttpPost("verify-mfa")]
        [EnableRateLimiting("OtpVerifyLimit")]
        [Idempotent]
        public async Task<ActionResult> VerifyMfa(VerifyMfaDto model)
        {
            // 1.1 Use the overloaded method to get attempt counts
            var (isValid, storedEmail, attemptsLeft) = await otpService.VerifyOtpWithAttemptsAsync(model.ChallengeId, model.OtpCode, OtpPurpose.MfaLogin);

            //1. 2. Security check: Ensure OTP is valid and belongs to this user
            if (!isValid || storedEmail != model.Email)
            {
                if (attemptsLeft > 0)
                    return BadRequest(new { Message = $"Invalid code. You have {attemptsLeft} attempt(s) left." });

                return BadRequest(new { Message = "Invalid or expired OTP. Please log in again." });
            }

            // 2. Security check: Ensure the email in Redis matches the email they are trying to log into
            if (storedEmail != model.Email)
            {
                return BadRequest(new { message = "OTP does not match the requested account." });
            }

            // 3. Fetch the user to generate their JWT tokens
            var user = await userManager.FindByEmailAsync(model.Email);
            if (user == null) return Unauthorized("User not found.");

            // 4. Save trusted device/IP footprint
            await RecordSuccessfulLoginAsync(user.Id, wasMfaChallenged: true);

            // 5. Issue JWT & Refresh Token
            await SetRefreshToken(user, tokenService, userManager);

            var userDto = await user.ToDto(tokenService, userManager);
            SetAccessTokenCookie(userDto.Token);
            userDto.Token = string.Empty;

            return Ok(userDto);
        }

        private async Task RecordSuccessfulLoginAsync(string userId, bool wasMfaChallenged)
        {
            var history = new UserLoginHistory
            {
                UserId = userId,
                IpAddress = riskService.GetClientIp(HttpContext),
                UserAgent = HttpContext.Request.Headers.UserAgent.ToString(),
                LoggedInAtUtc = DateTime.UtcNow,
                WasMfaChallenged = wasMfaChallenged
            };

            unitOfWork.UserLoginHistoryRepository.AddLoginHistory(history);
            await unitOfWork.Complete();
        }


        [Authorize]
        [HttpPost("setup-mfa/request")]
        [Idempotent]
        public async Task<ActionResult> RequestMfaSetup(SetupMfaRequestDto dto)
        {

            // 1. Get the authenticated user
            var email = User.FindFirstValue(ClaimTypes.Email);
            var user = await userManager.FindByEmailAsync(email);

            if (user == null) return Unauthorized("User not found.");

            // 1.1. Check Rate Limit via the OtpService FIRST
            bool isRateLimited = await otpService.IsRateLimitedAsync(user.Email!, OtpPurpose.MfaSetup);
            if (isRateLimited)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new { Message = "Too many requests. Please try again later." });
            }

            // 2. Generate the OTP challenge, bound to the phone number it is sent to,
            //    so verify cannot save a different number with this code.
            var phoneNumber = BdMobileNumber.Normalize(dto.PhoneNumber);
            var (challengeId, plainOtp) = await otpService.GenerateOtpAsync(user.Email!, OtpPurpose.MfaSetup, phoneNumber);

            var userId = User.GetMemberId();

            // 3. Send SMS via Hangfire to the NEW phone number
            backgroundJobClient.Enqueue<MfaOtpSmsJob>(
                job => job.SendMfaOtpSmsAsync(phoneNumber, plainOtp, MfaAction.SecurityVerification,userId));

            // 4. Return challenge ID for the frontend to hold onto
            return Ok(new
            {
                challengeId = challengeId,
                message = "OTP sent to verify your phone number."
            });
        }

        [Authorize]
        [HttpPost("setup-mfa/verify")]
        [EnableRateLimiting("OtpVerifyLimit")]
        [Idempotent]
        public async Task<ActionResult<UserDto>> VerifyMfaSetup(SetupMfaVerifyDto dto)
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            var user = await userManager.FindByEmailAsync(email);

            if (user == null) return Unauthorized();

            // 1. Use the overloaded method that returns the remaining attempts.
            //    The phone number is part of the check: it must be the one the code was sent to.
            var phoneNumber = BdMobileNumber.Normalize(dto.PhoneNumber);
            var (isValid, verifiedEmail, attemptsLeft) = await otpService.VerifyOtpWithAttemptsAsync(dto.ChallengeId, dto.OtpCode, OtpPurpose.MfaSetup, phoneNumber);

            // Security check: Send back the precise remaining attempts
            if (!isValid || verifiedEmail != user.Email)
            {
                if (attemptsLeft > 0)
                    return BadRequest(new { Message = $"Invalid code. You have {attemptsLeft} attempt(s) left." });

                return BadRequest(new { Message = "Invalid or expired OTP code. Please request a new one." });
            }

            // 2. Apply the MFA settings to the user
            user.PhoneNumber = phoneNumber;
            user.PhoneNumberConfirmed = true;
            user.TwoFactorEnabled = true;

            var updateResult = await userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
                return BadRequest(new { Message = "Failed to enable MFA on your account." });

            // 3. Return the updated UserDto
            return await user.ToDto(tokenService, userManager);
        }


        [HttpGet("me")]
        public async Task<ActionResult<UserDto>> GetCurrentUser()
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            // If no cookie is present, return 204 (No Content) instead of 401 (Unauthorized)
            if (string.IsNullOrEmpty(email)) return NoContent();

            var user = await userManager.Users
                .Include(x => x.Member)
                .SingleOrDefaultAsync(x => x.Email == email);

            if (user == null) return Unauthorized();

            var userDto = await user.ToDto(tokenService, userManager);
            userDto.Token = string.Empty; // Ensure we don't send the token string back

            return Ok(userDto);
        }

        [HttpGet("test-ip")]
        public IActionResult GetClientIp()
        {
            var connectionIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            var forwardedHeader = HttpContext.Request.Headers["X-Forwarded-For"].ToString();

            return Ok(new
            {
                ResolvedIp = connectionIp ?? "Unknown",
                RawHeader = forwardedHeader
            });
        }



    }

}
