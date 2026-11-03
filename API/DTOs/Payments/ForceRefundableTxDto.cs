namespace API.DTOs.Payments
{
    public class ForceRefundableTxDto
    {
        public Guid Id { get; set; }
        public string TranId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string UserEmail { get; set; } = string.Empty;
        public string SubscriptionTier { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public DateTime? PaidAt { get; set; }
        public string? PreviousRefundStatus { get; set; }
    }
}
