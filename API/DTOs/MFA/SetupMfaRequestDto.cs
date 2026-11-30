using System.ComponentModel.DataAnnotations;
using API.Helpers;

namespace API.DTOs.MFA
{
    public class SetupMfaRequestDto
    {
        [Required]
        [RegularExpression(BdMobileNumber.Pattern, ErrorMessage = BdMobileNumber.ErrorMessage)]
        public string PhoneNumber { get; set; }
    }
}
