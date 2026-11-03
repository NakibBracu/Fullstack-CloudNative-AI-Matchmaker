using API.Interfaces;

namespace API.Jobs
{
    public class SupportEmailJob(
         IEmailSender emailSender,
         ILogger<SupportEmailJob> logger)
    {
        public async Task SendTicketAckAsync(
            string email,
            string name,
            string ticketNumber,
            string magicLink)
        {
            logger.LogInformation(
                "Starting support acknowledgment email job for {Email}. Ticket: {TicketNumber}",
                email, ticketNumber);

            // 1. Standardize the base subject
            var subject = $"Support Ticket: {ticketNumber}";

            var htmlContent = $"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="UTF-8">
                <title>Support Request Received</title>
            </head>
            <body style="font-family: Arial, sans-serif; line-height: 1.6; color: #333;">
                <h2>Support Request Received</h2>
                
                <p>Hi {name},</p>
                
                <p>We received your support ticket <strong>{ticketNumber}</strong>.</p>
                
                <p>You can track the status of your issue at any time using your secure link below:</p>
                
                <p>
                    <a href="{magicLink}" 
                       style="display: inline-block; padding: 12px 20px; background-color: #570df8; color: white; text-decoration: none; border-radius: 6px;">
                        View Ticket Status
                    </a>
                </p>
                
                <p style="font-size: 13px; color: #666;">
                    Or paste this into your browser:<br>
                    {magicLink}
                </p>
                
                <hr style="border: none; border-top: 1px solid #eee; margin: 20px 0;" />
                <p style="font-size: 12px; color: #777;">Please do not share this link with anyone, as it grants access to view your ticket details.</p>
            </body>
            </html>
            """;

            var textContent = $"""
            Hi {name},

            We received your support ticket {ticketNumber}.

            Track your status here: 
            {magicLink}

            Please do not share this link with anyone.
            """;

            await emailSender.SendEmailAsync(email, name, subject, htmlContent, textContent);

            logger.LogInformation(
                "Support acknowledgment email job completed for {Email}.", email);
        }

        public async Task SendSupportReplyAsync(
            string email,
            string ticketNumber,
            string replyMessage)
        {
            logger.LogInformation(
                "Starting support reply email job for {Email}. Ticket: {TicketNumber}",
                email, ticketNumber);

            // 2. Prefix the exact same base subject with "Re: "
            var subject = $"Re: Support Ticket: {ticketNumber}";

            var formattedHtmlMessage = replyMessage
                .Replace("\r\n", "<br>")
                .Replace("\n", "<br>");

            var htmlContent = $"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="UTF-8">
            </head>
            <body style="font-family: Arial, sans-serif; line-height: 1.6; color: #333;">
                <h3>Update Regarding Ticket {ticketNumber}</h3>
                
                <div style="background-color: #f8fafc; border-left: 4px solid #570df8; padding: 16px; margin: 20px 0;">
                    {formattedHtmlMessage}
                </div>
                
                <p style="font-size: 13px; color: #555;">If you need more help, you can respond directly to this email.</p>
            </body>
            </html>
            """;

            var textContent = $"""
            Update regarding ticket {ticketNumber}:

            {replyMessage}

            If you need more help, you can respond directly to this email.
            """;

            await emailSender.SendEmailAsync(email, email, subject, htmlContent, textContent);

            logger.LogInformation(
                "Support reply email job completed for {Email}.", email);
        }
    }
}
