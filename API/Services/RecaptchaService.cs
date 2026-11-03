using System.Text.Json;
using API.Helpers;
using API.Interfaces;
using Microsoft.Extensions.Options;

namespace API.Services
{
    public class RecaptchaService(
     HttpClient httpClient,
     IOptions<RecaptchaSettings> settings) : IRecaptchaService
    {
        private readonly HttpClient _httpClient = httpClient;
        private readonly RecaptchaSettings _settings = settings.Value;

        public async Task<bool> VerifyAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            var response = await _httpClient.PostAsync(
                "https://www.google.com/recaptcha/api/siteverify",
                new FormUrlEncodedContent(
                [
                    new KeyValuePair<string, string>(
                    "secret",
                    _settings.SecretKey),

                new KeyValuePair<string, string>(
                    "response",
                    token)
                ]));

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var json = await response.Content.ReadAsStringAsync();

            var result = JsonSerializer.Deserialize<RecaptchaResponse>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            return result?.Success == true;
        }

        private sealed class RecaptchaResponse
        {
            public bool Success { get; set; }

            public string? Hostname { get; set; }

            public string[]? ErrorCodes { get; set; }
        }
    }
}
