namespace API.Entities
{
    public class ProcessedWebhook
    {
        public Guid Id { get; set; }
        public required string TranId { get; set; }
        public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    }
}
