namespace API.Helpers
{
    public class SmsSettings
    {
        public required string ApiKey { get; set; }
        public required string SenderId { get; set; }
        public string BaseUrl { get; set; } = "http://bulksmsbd.net/api/smsapi";
    }
}
