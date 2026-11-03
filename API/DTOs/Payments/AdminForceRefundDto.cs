using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Payments
{
    public class AdminForceRefundDto
    {
        [Required]
        public string AdminNotes { get; set; } = string.Empty;
    }
}
