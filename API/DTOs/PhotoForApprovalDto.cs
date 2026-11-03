namespace API.DTOs
{
    public class PhotoForApprovalDto
    {
        public long Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public string MemberId { get; set; } = string.Empty;

        // Include this if you want to display the user's name on the admin UI card.
        // It requires eager loading or projecting from the Member navigation property.
        public string? DisplayName { get; set; }
    }
}
