using System.ComponentModel.DataAnnotations;
using API.Helpers;

namespace API.DTOs;

public class RegisterDto
{

    [Required]
    public string DisplayName { get; set; } = "";
    [Required]
    [EmailAddress]
    public required string Email { get; set; } = "";

    [Required]
    [MinLength(4)]
    public required string Password { get; set; } = "";

    [Required]
    [RegularExpression(Genders.ValidationPattern, ErrorMessage = Genders.ValidationMessage)]
    public string Gender { get; set; } = string.Empty;
    [Required]
    public string City { get; set; } = string.Empty;
    [Required]
    public string Country { get; set; } = string.Empty;
    [Required]
    public DateOnly DateOfBirth { get; set; }

    public string RecaptchaToken { get; set; } = string.Empty;
}
