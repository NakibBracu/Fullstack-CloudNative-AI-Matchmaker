using API.Interfaces;

namespace API.Jobs
{
    public class PasswordResetOtpEmailJob(
     IEmailSender emailSender,
     ILogger<PasswordResetOtpEmailJob> logger)
    {
        public async Task SendOtpEmailAsync(
            string email,
            string displayName,
            string otpCode)
        {
            logger.LogInformation(
                "Starting password reset OTP email job for {Email}.",
                email);

            var subject = "Your Password Reset Code - MatchMaking";

            var htmlContent = $"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="UTF-8">
                <title>Password Reset Code</title>
            </head>

            <body>
                <h2>Hello {displayName},</h2>

                <p>
                    We received a request to reset the password for your MatchMaking account.
                </p>

                <p>
                    Please use the following 6-digit code to verify your identity. 
                    <b>This code is valid for 10 minutes.</b>
                </p>

                <div style="margin: 20px 0;">
                    <span style="
                            display:inline-block;
                            padding:12px 24px;
                            background-color:#f3f4f6;
                            color:#111827;
                            font-size: 24px;
                            font-weight: bold;
                            letter-spacing: 4px;
                            border-radius:6px;
                            border: 1px solid #e5e7eb;
                        ">
                        {otpCode}
                    </span>
                </div>

                <p>
                    If you did not request a password reset, 
                    please ignore this email or contact support if you have concerns.
                </p>

                <p>
                    Regards,<br>
                    MatchMaking Team
                </p>
            </body>
            </html>
            """;

            var textContent = $"""
            Hello {displayName},

            We received a request to reset the password for your MatchMaking account.

            Please use the following 6-digit code to verify your identity:
            
            {otpCode}

            This code is valid for 10 minutes.

            If you did not request a password reset, 
            please ignore this email or contact support if you have concerns.

            Regards,
            MatchMaking Team
            """;

            await emailSender.SendEmailAsync(
                email,
                displayName,
                subject,
                htmlContent,
                textContent);

            logger.LogInformation(
                "Password reset OTP email job completed for {Email}.",
                email);
        }
    }
}
