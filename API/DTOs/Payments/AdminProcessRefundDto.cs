using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Payments
{
    public class AdminProcessRefundDto
    {
        [Required]
        public bool Approve { get; set; } // true for Approve, false for Reject

        public string? AdminNotes { get; set; }
    }
}
