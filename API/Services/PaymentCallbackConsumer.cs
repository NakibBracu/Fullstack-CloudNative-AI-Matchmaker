using API.Data;
using API.DTOs.Payments;
using API.Entities;
using API.Interfaces;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace API.Services
{
    public class PaymentCallbackConsumer(
        IPaymentService paymentService,
        AppDbContext dbContext,
        ILogger<PaymentCallbackConsumer> logger
        ) : IConsumer<IPaymentCallbackEvent>
    {
        public async Task Consume(ConsumeContext<IPaymentCallbackEvent> context)
        {
            var message = context.Message;

            // ==============================================================
            // 1. THE IDEMPOTENCY LOCK (Using the ProcessedWebhooks table)
            // ==============================================================
            try
            {
                dbContext.ProcessedWebhooks.Add(new ProcessedWebhook
                {
                    TranId = message.TranId
                });

                // If TranId already exists, this triggers a DbUpdateException because of the Unique Index
                await dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // We have already processed this transaction!
                logger.LogWarning("Duplicate SSLCommerz webhook ignored for TranId: {TranId}", message.TranId);

                // Return safely. MassTransit will mark the message as "consumed" 
                // so it doesn't get stuck in an infinite retry loop.
                return;
            }

            // ==============================================================
            // 2. BUSINESS LOGIC (Guaranteed to only run ONCE)
            // ==============================================================
            logger.LogInformation("Processing new payment IPN for TranId: {TranId}", message.TranId);

            await paymentService.ProcessQueuedIpnAsync(message);
        }
    }
}
