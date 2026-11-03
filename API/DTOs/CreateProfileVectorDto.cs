namespace API.DTOs
{
    public class CreateProfileVectorDto
    {
        public string UserId { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public int Age { get; set; }

        // Properties that actually exist in your Member class
        public string DisplayName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;

        public string? ImageUrl { get; set; }
    }
}
