using System.ComponentModel.DataAnnotations;

namespace API.DTOs
{
    public record DemoVideoDto(
        int Id,
        string Title,
        string? Description,
        string YouTubeVideoId,
        int DisplayOrder,
        bool IsPublished,
        DateTime CreatedAt);

    public class UpsertDemoVideoDto
    {
        [Required, StringLength(300, MinimumLength = 2)]
        public string Title { get; set; } = string.Empty;

        [StringLength(5000)]
        public string? Description { get; set; }

        /// <summary>A YouTube link (watch / youtu.be / embed / shorts) or a bare 11-char id.</summary>
        [Required, StringLength(300)]
        public string YouTubeUrl { get; set; } = string.Empty;

        [Range(0, 10_000)]
        public int DisplayOrder { get; set; }

        public bool IsPublished { get; set; } = true;
    }
}
