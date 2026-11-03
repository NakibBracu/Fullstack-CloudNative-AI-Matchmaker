using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

namespace API.Services
{
    public class BrevoEmailSender(
     HttpClient httpClient,
     IOptions<BrevoSettings> brevoOptions,
     ILogger<BrevoEmailSender> logger) : IEmailSender
    {
        private readonly BrevoSettings settings = brevoOptions.Value;

        public async Task SendEmailAsync(
            string recipientEmail,
            string recipientName,
            string subject,
            string htmlContent,
            string textContent)
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                throw new InvalidOperationException(
                    "Brevo API key is not configured.");
            }

            if (string.IsNullOrWhiteSpace(settings.FromEmail))
            {
                throw new InvalidOperationException(
                    "Brevo sender email is not configured.");
            }

            var request = new HttpRequestMessage(
                HttpMethod.Post,
                settings.ApiUrl);

            request.Headers.Add("api-key", settings.ApiKey);
            request.Headers.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));

            request.Content = JsonContent.Create(new
            {
                sender = new
                {
                    name = settings.FromName,
                    email = settings.FromEmail
                },

                to = new[]
                {
                new
                {
                    email = recipientEmail,
                    name = recipientName
                }
            },

                subject,

                htmlContent,

                textContent
            });

            var response = await httpClient.SendAsync(request);

            var responseBody =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "Brevo email failed. Recipient: {RecipientEmail}, StatusCode: {StatusCode}, Response: {Response}",
                    recipientEmail,
                    response.StatusCode,
                    responseBody);

                throw new HttpRequestException(
                    $"Brevo returned {(int)response.StatusCode}: {responseBody}");
            }

            logger.LogInformation(
                "Email successfully sent through Brevo to {RecipientEmail}. Response: {Response}",
                recipientEmail,
                responseBody);
        }

        public async Task SendTicketReceivedAckAsync(string toEmail, string toName, string ticketNumber, string magicLink)
        {
            var subject = $"We received your request ({ticketNumber})";

            var htmlContent = $"""
        <div style="font-family: Arial, sans-serif; line-height: 1.6; color: #333;">
          <h2>Support Request Received</h2>
          <p>Hi {toName},</p>
          <p>We received your support ticket <strong>{ticketNumber}</strong>.</p>
          <p>You can track the status of your issue at any time using your secure link below:</p>
          <p><a href="{magicLink}" style="display: inline-block; padding: 10px 20px; background-color: #4f46e5; color: white; text-decoration: none; border-radius: 5px;">View Ticket Status</a></p>
          <p>Or paste this into your browser: <br><span style="font-size: 12px; color: #666;">{magicLink}</span></p>
          <hr style="border: none; border-top: 1px solid #eee; margin: 20px 0;" />
          <p style="font-size: 12px; color: #777;">Please do not share this link with anyone, as it grants access to view your ticket details.</p>
        </div>
        """;

            var textContent = $"Hi {toName},\n\nWe received your support ticket {ticketNumber}.\n\nTrack your status here: {magicLink}";

            await SendEmailAsync(toEmail, toName, subject, htmlContent, textContent);
        }

        public async Task SendSupportReplyAsync(
            string toEmail,
            string ticketNumber,
            string replyMessage)
        {
            var subject = $"Re: Your Support Ticket ({ticketNumber})";

            var formattedHtmlMessage = replyMessage
                .Replace("\r\n", "<br>")
                .Replace("\n", "<br>");

            var htmlContent = $"""
                <div style="font-family: Arial, sans-serif; line-height: 1.6; color: #333;">
                  <h3>Update Regarding Ticket {ticketNumber}</h3>
                  <div style="background-color: #f8fafc; border-left: 4px solid #4f46e5; padding: 12px 16px; margin: 16px 0;">
                    {formattedHtmlMessage}
                  </div>
                  <p style="font-size: 13px; color: #555;">If you need more help, you can respond directly to this email.</p>
                </div>
                """;

            var textContent = $"Update regarding ticket {ticketNumber}:\n\n{replyMessage}\n\nIf you need more help, you can respond directly to this email.";

            await SendEmailAsync(toEmail, toEmail, subject, htmlContent, textContent);
        }

        // ====================================================================
        // NEW METHOD: SendEmailWithAttachmentsAsync
        // ====================================================================
        public async Task SendEmailWithAttachmentsAsync(
            string recipientEmail,
            string recipientName,
            string subject,
            string htmlContent,
            string textContent,
            IEnumerable<EmailAttachment> attachments)
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.FromEmail))
                throw new InvalidOperationException("Brevo API key or sender email is not configured.");

            var request = new HttpRequestMessage(HttpMethod.Post, settings.ApiUrl);
            request.Headers.Add("api-key", settings.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            // Convert attachments to Base64 specifically for this request
            var formattedAttachments = attachments.Select(a => new
            {
                name = a.Name,
                content = Convert.ToBase64String(a.Content)
            }).ToArray();

            var payload = new
            {
                sender = new { name = settings.FromName, email = settings.FromEmail },
                to = new[] { new { email = recipientEmail, name = recipientName } },
                subject,
                htmlContent,
                textContent,
                attachment = formattedAttachments // Safely included only in this method
            };

            // Standard JSON serialization is fine here since attachment will never be null
            request.Content = JsonContent.Create(payload, new MediaTypeHeaderValue("application/json"));

            var response = await httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Brevo attachment email failed. Recipient: {Email}, Status: {Status}, Response: {Response}", recipientEmail, response.StatusCode, responseBody);
                throw new HttpRequestException($"Brevo returned {(int)response.StatusCode}");
            }

            logger.LogInformation("Attachment email sent via Brevo to {Email}", recipientEmail);
        }
    }
}
