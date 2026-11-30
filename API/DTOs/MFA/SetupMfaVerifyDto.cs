using System.ComponentModel.DataAnnotations;
using API.Helpers;

namespace API.DTOs.MFA
{
    public class SetupMfaVerifyDto
    {
        // Same rule as SetupMfaRequestDto: this is the number saved on the user, so it must be Bangladeshi too.
        [Required]
        [RegularExpression(BdMobileNumber.Pattern, ErrorMessage = BdMobileNumber.ErrorMessage)]
        public string PhoneNumber { get; set; }

        [Required]
        public string ChallengeId { get; set; }

        [Required]
        public string OtpCode { get; set; }
    }
}
