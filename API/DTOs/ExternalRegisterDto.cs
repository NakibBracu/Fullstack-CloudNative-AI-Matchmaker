using System.ComponentModel.DataAnnotations;
using API.Helpers;

namespace API.DTOs
{
    public class ExternalRegisterDto
    {
        [Required]
        public string TempToken { get; set; } = null!; // The JWT we generate during callback

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        public string DisplayName { get; set; } = null!;

        [Required]
        [RegularExpression(Genders.ValidationPattern, ErrorMessage = Genders.ValidationMessage)]
        public string Gender { get; set; } = null!;

        [Required]
        public DateOnly DateOfBirth { get; set; }

        [Required]
        public string City { get; set; } = null!;

        [Required]
        public string Country { get; set; } = null!;

        public string? RecaptchaToken { get; set; }
    }
}
