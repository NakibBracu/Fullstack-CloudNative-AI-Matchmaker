namespace API.Entities
{
    /// <summary>
    /// A walkthrough / demo video shown publicly on the /demos page.
    /// Only the 11-char YouTube video id is stored — never a raw URL — so the
    /// client can build the embed URL itself and nothing arbitrary ends up in an iframe src.
    /// </summary>
    public class DemoVideo
    {
        public int Id { get; set; }
        public required string Title { get; set; }
        public string? Description { get; set; }
        public required string YouTubeVideoId { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsPublished { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
