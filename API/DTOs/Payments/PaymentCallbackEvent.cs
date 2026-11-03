namespace API.DTOs.Payments
{
    public class PaymentCallbackEvent : IPaymentCallbackEvent
    {
        public string TranId { get; set; }
        public string ValId { get; set; }
        public string Status { get; set; }
    }
}
