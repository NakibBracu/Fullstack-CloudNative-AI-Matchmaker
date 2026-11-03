namespace API.DTOs
{
    public class GenerateOtpDto
    {
        public string Email { get; set; }
        public string RecaptchaToken { get; set; } = string.Empty; // Added
    }
}
