using System.Text.RegularExpressions;

namespace API.Helpers
{
    public static partial class YouTubeHelper
    {
        // YouTube ids are exactly 11 chars from [A-Za-z0-9_-]
        [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
        private static partial Regex IdRegex();

        private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
        {
            "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
            "youtu.be", "www.youtu.be",
            "youtube-nocookie.com", "www.youtube-nocookie.com"
        };

        /// <summary>
        /// Accepts a bare video id or any common YouTube link
        /// (watch?v=, youtu.be/, /embed/, /shorts/, /live/, /v/) and returns the 11-char id,
        /// or null if the input is not a recognisable YouTube video.
        /// </summary>
        public static string? ExtractVideoId(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            input = input.Trim();

            if (IdRegex().IsMatch(input)) return input;

            if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                input = "https://" + input;
            }

            if (!Uri.TryCreate(input, UriKind.Absolute, out var uri)) return null;
            if (!AllowedHosts.Contains(uri.Host)) return null;

            string? candidate = null;
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (uri.Host.EndsWith("youtu.be", StringComparison.OrdinalIgnoreCase))
            {
                candidate = segments.FirstOrDefault();
            }
            else if (segments.Length >= 2 &&
                     segments[0] is "embed" or "shorts" or "live" or "v")
            {
                candidate = segments[1];
            }
            else if (segments.Length >= 1 && segments[0] == "watch")
            {
                candidate = System.Web.HttpUtility.ParseQueryString(uri.Query)["v"];
            }

            return candidate != null && IdRegex().IsMatch(candidate) ? candidate : null;
        }
    }
}
