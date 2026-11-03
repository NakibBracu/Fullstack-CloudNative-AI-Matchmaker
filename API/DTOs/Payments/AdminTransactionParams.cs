using API.Helpers;

namespace API.DTOs.Payments
{
    public class AdminTransactionParams : PagingParams
    {
        public string? SearchTerm { get; set; }
    }
}
