using API.Interfaces;

namespace API.Jobs
{
    public class RegistrationEmailJob(
     IEmailSender emailSender,
     ILogger<RegistrationEmailJob> logger)
    {
        public async Task SendConfirmationEmailAsync(
            string email,
            string displayName,
            string confirmationLink)
        {
            logger.LogInformation(
                "Starting registration confirmation email job for {Email}.",
                email);

            var subject = "Confirm your MatchMaking account";

            var htmlContent = $"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="UTF-8">
                <title>Confirm your MatchMaking account</title>
            </head>

            <body>
                <h2>Welcome to MatchMaking, {displayName}!</h2>

                <p>
                    Thank you for creating your account.
                </p>

                <p>
                    Please confirm your email address by clicking the
                    button below.
                </p>

                <p>
                    <a href="{confirmationLink}"
                       style="
                           display:inline-block;
                           padding:12px 20px;
                           background-color:#570df8;
                           color:white;
                           text-decoration:none;
                           border-radius:6px;
                       ">
                        Confirm Email
                    </a>
                </p>

                <p>
                    If you did not create this account,
                    you can safely ignore this email.
                </p>

                <p>
                    Regards,<br>
                    MatchMaking Team
                </p>
            </body>
            </html>
            """;

            var textContent = $"""
            Welcome to MatchMaking, {displayName}!

            Thank you for creating your account.

            Please confirm your email address using this link:

            {confirmationLink}

            If you did not create this account,
            you can safely ignore this email.

            MatchMaking Team
            """;

            await emailSender.SendEmailAsync(
                email,
                displayName,
                subject,
                htmlContent,
                textContent);

            logger.LogInformation(
                "Registration confirmation email job completed for {Email}.",
                email);
        }
    }
}
