namespace API.DTOs
{
    public class VideoCallDto
    {
        public string CallId { get; set; } = string.Empty;

        public string RoomName { get; set; } = string.Empty;

        public string CallerId { get; set; } = string.Empty;

        public string CallerDisplayName { get; set; } = string.Empty;

        public string RecipientId { get; set; } = string.Empty;

        /// <summary>The caller's Jitsi token for this room; null while Jitsi JWT auth is not configured.</summary>
        public string? JitsiToken { get; set; }
    }
}
