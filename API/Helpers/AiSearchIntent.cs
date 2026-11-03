namespace API.Helpers
{
    // Add this at the bottom of AiMatchService.cs
    public class AiSearchIntent
    {
        public string? Gender { get; set; }
        public int? MinAge { get; set; }
        public int? MaxAge { get; set; }
        public string? SemanticPrompt { get; set; }
    }
}
