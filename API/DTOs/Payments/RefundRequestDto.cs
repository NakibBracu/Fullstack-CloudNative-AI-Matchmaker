using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Payments
{
    public class RefundRequestDto
    {
        [Required]
        public string TranId { get; set; } = string.Empty;

        [Required]
        [StringLength(500, MinimumLength = 10)]
        public string Reason { get; set; } = string.Empty;
    }
}
