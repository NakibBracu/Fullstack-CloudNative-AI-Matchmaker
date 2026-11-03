namespace API.DTOs
{
    public class VideoCallDto
    {
        public string CallId { get; set; } = string.Empty;

        public string RoomName { get; set; } = string.Empty;

        public string CallerId { get; set; } = string.Empty;

        public string CallerDisplayName { get; set; } = string.Empty;

        public string RecipientId { get; set; } = string.Empty;
    }
}
