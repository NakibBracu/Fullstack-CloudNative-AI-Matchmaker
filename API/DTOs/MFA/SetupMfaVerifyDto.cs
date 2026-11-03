using System.ComponentModel.DataAnnotations;

namespace API.DTOs.MFA
{
    public class SetupMfaVerifyDto
    {
        [Required]
        public string PhoneNumber { get; set; }

        [Required]
        public string ChallengeId { get; set; }

        [Required]
        public string OtpCode { get; set; }
    }
}
