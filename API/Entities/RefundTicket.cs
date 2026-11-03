using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace API.Entities
{
    public class RefundTicket
    {
        [Key]
        public Guid Id { get; set; }

        public Guid PaymentTransactionId { get; set; }

        public string UserId { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;

        // Statuses: "PENDING", "APPROVED", "REJECTED"
        public string Status { get; set; } = "PENDING";

        public string? AdminNotes { get; set; }
        public string? ResolvedByAdminId { get; set; }

        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ResolvedAt { get; set; }

        public PaymentTransaction Transaction { get; set; } = null!;
    }
}
