namespace API.DTOs.Payments
{
    public class PaymentRequestDto
    {
        public string Tier { get; set; }
        public decimal Amount { get; set; }
    }
}
