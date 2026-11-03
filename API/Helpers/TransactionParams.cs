namespace API.Helpers
{
    public class TransactionParams : PagingParams
    {
        public string? TranId { get; set; }
        public string? Status { get; set; } // Filter by SUCCESS, PENDING, REFUNDED, etc.
        public string? SubscriptionTier { get; set; }
        public string OrderBy { get; set; } = "dateDesc"; // default sorting
    }
}
