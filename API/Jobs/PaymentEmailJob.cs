using API.Entities;
using API.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace API.Jobs
{
    public class PaymentEmailJob(
        IEmailSender emailSender,
        IVoucherGeneratorService voucherGenerator,
        IUnitOfWork uow,
        UserManager<AppUser> userManager,
        ILogger<PaymentEmailJob> logger)
    {
        // 1. Accepts IDs, NOT objects
        public async Task SendPaymentSuccessWithVoucherAsync(string userId, string transactionId)
        {
            logger.LogInformation("Starting payment email job for TranId: {TranId}", transactionId);

            // 2. Fetch fresh data inside the background context
            var user = await userManager.FindByIdAsync(userId);
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(transactionId);

            if (user == null || transaction == null)
            {
                logger.LogError("Could not find User ({UserId}) or Transaction ({TranId}) for email job.", userId, transactionId);
                return;
            }

            // 3. Generate PDF Stream
            await using var pdfStream = voucherGenerator.GenerateVoucherStream(user, transaction);

            using var memoryStream = new MemoryStream();
            await pdfStream.CopyToAsync(memoryStream);
            var pdfBytes = memoryStream.ToArray();

            // 4. Email Content
            var subject = $"Payment Successful - Voucher #{transaction.TranId}";
            var htmlContent = $"<p>Hi {user.DisplayName ?? user.Email},</p><p>Your payment was successful. Find your voucher attached.</p>";
            var textContent = $"Hi {user.DisplayName ?? user.Email},\nYour payment was successful. Find your voucher attached.";

            var attachment = new EmailAttachment($"Voucher_{transaction.TranId}.pdf", pdfBytes);

            // 5. Send Email
            await emailSender.SendEmailWithAttachmentsAsync(
                user.Email,
                user.DisplayName ?? user.Email,
                subject,
                htmlContent,
                textContent,
                new[] { attachment }
            );

            logger.LogInformation("Payment success email sent to {Email}", user.Email);
        }
    }
}
