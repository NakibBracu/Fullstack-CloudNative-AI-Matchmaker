using API.Helpers;

namespace API.DTOs.Payments
{
    public class RefundParams : PagingParams
    {
        public string? SearchTerm { get; set; }
        public string? DateRange { get; set; } // e.g., "today", "thisWeek", "thisMonth"
    }
}
