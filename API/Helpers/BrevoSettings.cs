namespace API.Helpers
{
    public class BrevoSettings
    {
        public string ApiKey { get; set; } = string.Empty;

        public string FromEmail { get; set; } = string.Empty;

        public string FromName { get; set; } = "MatchMaking";

        public string ApiUrl { get; set; } =
            "https://api.brevo.com/v3/smtp/email";
    }
}
