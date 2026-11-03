using API.Entities;

namespace API.Interfaces
{
    public interface IEmailSender
    {
        Task SendEmailAsync(
            string recipientEmail,
            string recipientName,
            string subject,
            string htmlContent,
            string textContent);


        //  The NEW dedicated method for attachments
        Task SendEmailWithAttachmentsAsync(
            string recipientEmail,
            string recipientName,
            string subject,
            string htmlContent,
            string textContent,
            IEnumerable<EmailAttachment> attachments);

        Task SendTicketReceivedAckAsync(string toEmail, string toName, string ticketNumber, string magicLink);

        Task SendSupportReplyAsync(
            string toEmail,
            string ticketNumber,
            string replyMessage);
    }
}
