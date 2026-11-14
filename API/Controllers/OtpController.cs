using API.DTOs;
using API.Entities;
using API.Enums;
using API.Filters;
using API.Interfaces;
using API.Metrics;
using API.Services;
using Hangfire;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OtpController(ILogger<AccountController> logger,
         IBackgroundJobClient backgroundJobClient,
        IConfiguration configuration, IOtpService _otpService, UserManager<AppUser> userManager) : BaseApiController
    {
        [HttpPost("generate")]
        [EnableRateLimiting("OtpGenerateLimit")]
        [Idempotent]
        public async Task<IActionResult> Generate(
    [FromBody] GenerateOtpDto requestDto,
    [FromServices] IBackgroundJobClient backgroundJobs,
    [FromServices] IRecaptchaService recaptchaService,
    [FromServices] IUserBloomService bloomService // <-- Inject the Bloom Filter here
    )
        {
            // 1. Verify CAPTCHA First
            var captchaValid = await recaptchaService.VerifyAsync(requestDto.RecaptchaToken);
            if (!captchaValid)
            {
                return BadRequest(new { message = "reCAPTCHA verification failed. Please try again." });
            }

            string normalizedEmail = requestDto.Email.ToLowerInvariant();

            // 2. Check Rate Limit via the OtpService
            bool isRateLimited = await _otpService.IsRateLimitedAsync(normalizedEmail, OtpPurpose.PasswordReset);
            if (isRateLimited)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new { Message = "Too many requests. Please try again later." });
            }

            // --- ADDITION: FAST PATH WITH BLOOM FILTER ---
            bool mightExist = await bloomService.MightContainAsync(normalizedEmail);

            if (!mightExist)
            {
                // The filter guarantees the email is NOT in our database.
                // Instantly return the fake Challenge ID. Zero database load.
                return Ok(new
                {
                    ChallengeId = Guid.NewGuid().ToString(),
                    Message = "If an account exists, an OTP has been sent."
                });
            }
            // ---------------------------------------------

            // 3. SLOW PATH: Bloom says it might exist (or Redis is down). Check Identity.
            var user = await userManager.FindByEmailAsync(normalizedEmail);

            if (user != null)
            {
                // Only generate OTP and queue email if the user actually exists
                var (challengeId, plainOtp) = await _otpService.GenerateOtpAsync(user.Email!, OtpPurpose.PasswordReset);

                // Queue the email job via Hangfire
                backgroundJobs.Enqueue<API.Jobs.PasswordResetOtpEmailJob>(job =>
                    job.SendOtpEmailAsync(user.Email, user.DisplayName, plainOtp));

                // Return the real Challenge ID
                return Ok(new
                {
                    ChallengeId = challengeId,
                    Message = "If an account exists, an OTP has been sent."
                });
            }

            // 4. False positive from Bloom Filter (or Redis was down but DB confirmed no user).
            return Ok(new
            {
                ChallengeId = Guid.NewGuid().ToString(),
                Message = "If an account exists, an OTP has been sent."
            });
        }

        [HttpPost("verify")]
        [EnableRateLimiting("OtpVerifyLimit")]
        [Idempotent]
        public async Task<IActionResult> Verify([FromBody] VerifyOtpDto requestDto)
        {
            // 1. Verify OTP and get the attached email
            var (isValid, email, attemptsLeft) = await _otpService.VerifyOtpWithAttemptsAsync(requestDto.ChallengeId, requestDto.Otp, OtpPurpose.PasswordReset);

            if (!isValid)
            {
                if (attemptsLeft > 0)
                    return BadRequest(new { Error = $"Invalid code. You have {attemptsLeft} attempt(s) left." });

                return BadRequest(new { Error = "Invalid or expired OTP. Please request a new one." });
            }

            // 2. Fetch the user
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return BadRequest(new { Error = "User no longer exists." });
            }

            // 3. Generate the built-in Identity Password Reset Token
            // This token is useless for logging in; it only works for resetting passwords!
            var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);

            // Return the token AND the email (the client needs both for the final step)
            return Ok(new
            {
                Message = "OTP Verified",
                ResetToken = resetToken,
                Email = email
            });
        }
    }
}
