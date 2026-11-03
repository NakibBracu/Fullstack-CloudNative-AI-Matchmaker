using API.Helpers;

namespace API.DTOs
{
    public class PhotoModerationParams : CursorParams
    {
        // Add any specific filters here later (e.g., public string? Gender { get; set; })
        public string? DisplayName { get; set; }
        public string? Gender { get; set; }

    }
}
