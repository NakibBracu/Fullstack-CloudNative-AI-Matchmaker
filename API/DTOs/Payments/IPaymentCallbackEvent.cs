namespace API.DTOs.Payments
{
    // RabbitMQ Message Contract
    public interface IPaymentCallbackEvent
    {
        string TranId { get; set; }
        string ValId { get; set; }
        string Status { get; set; }
    }
}
