using API.Enums;

namespace API.Entities
{
    public class SupportTicket
    {
        public Guid Id { get; set; }
        public string TicketNumber { get; set; } = string.Empty; // e.g., "TK-48291"
        // The Cryptographic Access Token (The "Magic Link" Key)
        public string AccessToken { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        public TicketStatus Status { get; set; } = TicketStatus.Open;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? RepliedAt { get; set; }
        public string? AdminReply { get; set; }
    }
}
