namespace API.Helpers
{
    /// <summary>
    /// Must match JWT_APP_ID / JWT_APP_SECRET / JWT_ACCEPTED_AUDIENCES in jitsi/.env.
    /// In production these come from the root .env as Jitsi__AppSecret etc.
    /// </summary>
    public class JitsiSettings
    {
        public string AppId { get; set; } = "matchmaking";

        /// <summary>Empty = no tokens are issued (only valid while Jitsi runs with ENABLE_AUTH=0).</summary>
        public string AppSecret { get; set; } = string.Empty;

        public string Audience { get; set; } = "jitsi";

        public int TokenLifetimeMinutes { get; set; } = 240;
    }
}
