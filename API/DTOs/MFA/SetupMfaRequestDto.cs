using System.ComponentModel.DataAnnotations;

namespace API.DTOs.MFA
{
    public class SetupMfaRequestDto
    {
        [Required]
        [Phone]
        public string PhoneNumber { get; set; }
    }
}
