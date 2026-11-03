namespace API.DTOs.Payments
{
    public class TransactionHistoryDto
    {
        public Guid Id { get; set; }
        public string TranId { get; set; } = string.Empty;
        public string SubscriptionTier { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty; // Transaction status
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }

        // Refund specific properties for the UI
        public bool IsRefundable { get; set; }
        public bool HasPendingRefund { get; set; }
        public string? RefundStatus { get; set; } // If a ticket exists, what is its status?
    }
}
