using API.Enums;
using API.Interfaces;
using API.SignalR;
using Microsoft.AspNetCore.SignalR;

namespace API.Jobs
{
    public class MfaOtpSmsJob(
          ISmsService smsService,
          ILogger<MfaOtpSmsJob> logger,
          IHubContext<PresenceHub> hubContext
          )
    {
        public async Task SendMfaOtpSmsAsync(string mobileNumber, string otpCode, MfaAction action, string? userId = null)
        {
            var maskedNumber = MaskPhoneNumber(mobileNumber);

            logger.LogInformation(
                "Starting MFA OTP SMS job for mobile {MobileNumber}. Action: {Action}",
                maskedNumber, action);

            var message = GetMessageTemplate(otpCode, action);

            try
            {
                var success = await smsService.SendSmsAsync(mobileNumber, message);

                if (success)
                {
                    if (!string.IsNullOrEmpty(userId))
                    {
                        await hubContext.Clients.User(userId).SendAsync("OtpDeliverySuccess", "OTP sent successfully. Please check your phone.");
                    }

                    logger.LogInformation(
                        "MFA OTP SMS job completed successfully for {MobileNumber}.",
                        maskedNumber);
                }
                else
                {
                    if (!string.IsNullOrEmpty(userId))
                    {
                        // Push the failure notification to this specific user's frontend
                        await hubContext.Clients.User(userId).SendAsync("OtpDeliveryFailed", "SMS delivery failed. Please check your number or try again later.");
                    }

                    logger.LogWarning(
                        "MFA OTP SMS job failed to send via provider for {MobileNumber}. Hangfire will retry.",
                        maskedNumber);

                    throw new InvalidOperationException("SMS Provider returned a failure response.");
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "Exception occurred during MFA OTP SMS job for {MobileNumber}.",
                    maskedNumber);
                throw;
            }
        }

        private string GetMessageTemplate(string otpCode, MfaAction action)
        {
            // Lock-screen optimized: App name first, followed immediately by the code and context.
            return action switch
            {
                MfaAction.Login => $"MatchMaking: {otpCode} is your login code. Valid for 10 mins. Do not share.",
                MfaAction.Registration => $"MatchMaking: {otpCode} is your registration code. Valid for 10 mins. Do not share.",
                MfaAction.PasswordReset => $"MatchMaking: {otpCode} is your password reset code. Valid for 10 mins. Do not share.",
                MfaAction.SecurityVerification => $"MatchMaking: {otpCode} is your security code to approve this request. Valid for 10 mins.",
                _ => $"MatchMaking: Your security code is {otpCode}. Valid for 10 mins. Do not share."
            };
        }

        private string MaskPhoneNumber(string number)
        {
            if (string.IsNullOrWhiteSpace(number) || number.Length < 7)
                return "****";

            return $"{number.Substring(0, 4)}***{number.Substring(number.Length - 4)}";
        }
    }
}
