using API.DTOs.Payments;

namespace API.Interfaces
{
    public interface IPaymentService
    {
        Task<string> InitiatePaymentAsync(string userId, string subscriptionTier, decimal amount);
        Task ProcessQueuedIpnAsync(IPaymentCallbackEvent message);
        Task HandleFailedOrCancelledPaymentAsync(IFormCollection form, string status);

        // New Refund Methods
        Task<bool> RequestRefundTicketAsync(string userId, string tranId, string reason);
        Task<bool> ProcessRefundTicketAsync(Guid ticketId, string adminId, bool approve, string? adminNotes);
        Task<bool> ForceRefundAsync(string tranId, string adminId, string adminNotes);

    }
}
