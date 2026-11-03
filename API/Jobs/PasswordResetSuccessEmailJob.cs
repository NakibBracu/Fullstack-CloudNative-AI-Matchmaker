using API.Interfaces;

namespace API.Jobs
{
    public class PasswordResetSuccessEmailJob(
    IEmailSender emailSender,
    ILogger<PasswordResetSuccessEmailJob> logger)
    {
        public async Task SendSuccessEmailAsync(
            string email,
            string displayName)
        {
            logger.LogInformation(
                "Starting password reset success email job for {Email}.",
                email);

            var subject = "Your Password Has Been Successfully Changed - MatchMaking";

            var htmlContent = $"""
        <!DOCTYPE html>
        <html>
        <head>
            <meta charset="UTF-8">
            <title>Password Changed Successfully</title>
        </head>

        <body style="font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; color: #374151; line-height: 1.6; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f9fafb;">
            
            <div style="background-color: #ffffff; border: 1px solid #e5e7eb; border-radius: 8px; padding: 32px; box-shadow: 0 4px 6px rgba(0, 0, 0, 0.05);">
                <h2 style="color: #111827; margin-top: 0; font-size: 24px;">Password Updated</h2>

                <p>Hello <b>{displayName}</b>,</p>

                <p>
                    This email is to confirm that the password for your MatchMaking account has been successfully changed.
                </p>

                <div style="margin: 24px 0; padding: 16px; background-color: #f0fdf4; border-left: 4px solid #16a34a; border-radius: 0 4px 4px 0;">
                    <p style="margin: 0; color: #166534; font-weight: 500; font-size: 16px;">
                        ✓ You can now use your new password to log in.
                    </p>
                </div>

                <p style="color: #4b5563; font-size: 15px; border-top: 1px solid #e5e7eb; padding-top: 20px; margin-top: 24px;">
                    <b>Security Alert:</b> If you did not make this change or suspect unauthorized access to your account, please contact our support team immediately to secure your account.
                </p>

                <p style="margin-bottom: 0; padding-top: 10px;">
                    Regards,<br>
                    <b>MatchMaking Team</b>
                </p>
            </div>

            <div style="text-align: center; margin-top: 24px; color: #9ca3af; font-size: 12px;">
                <p>This is an automated message, please do not reply directly to this email.</p>
                <p>&copy; {System.DateTime.UtcNow.Year} MatchMaking. All rights reserved.</p>
            </div>
        </body>
        </html>
        """;

            var textContent = $"""
        Hello {displayName},

        This email is to confirm that the password for your MatchMaking account has been successfully changed.

        You can now use your new password to log in.

        SECURITY ALERT:
        If you did not make this change or suspect unauthorized access to your account, please contact our support team immediately to secure your account.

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
                "Password reset success email job completed for {Email}.",
                email);
        }
    }
}
