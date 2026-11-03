using API.Helpers;
using API.Interfaces;
using Microsoft.Extensions.Options;

namespace API.Services
{
    public class BulkSmsBdService : ISmsService
    {
        private readonly HttpClient _httpClient;
        private readonly SmsSettings _smsSettings;
        private readonly ILogger<BulkSmsBdService> _logger;

        public BulkSmsBdService(
            HttpClient httpClient,
            IOptions<SmsSettings> smsSettings,
            ILogger<BulkSmsBdService> logger)
        {
            _httpClient = httpClient;
            _smsSettings = smsSettings.Value;
            _logger = logger;
        }
        //This specification specially designed for bulksmsbd
        public async Task<bool> SendSmsAsync(string mobileNumber, string message)
        {
            try
            {
                var cleanNumber = mobileNumber.Trim().Replace("+", "");

                var url = $"{_smsSettings.BaseUrl}" +
                          $"?api_key={Uri.EscapeDataString(_smsSettings.ApiKey)}" +
                          $"&senderid={Uri.EscapeDataString(_smsSettings.SenderId)}" +
                          $"&number={Uri.EscapeDataString(cleanNumber)}" +
                          $"&message={Uri.EscapeDataString(message)}";

                var response = await _httpClient.GetAsync(url);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    // BulkSMSBD explicitly uses "202" in the body for a successful submission
                    if (responseBody.Contains("202"))
                    {
                        _logger.LogInformation("SMS successfully sent to {Number}. Gateway response: {Result}", cleanNumber, responseBody);
                        return true;
                    }

                    // If HTTP was 200 but body doesn't contain 202, the API rejected the SMS.
                    LogSmsApiError(cleanNumber, responseBody);
                    return false;
                }

                // This catches pure network/server errors (e.g., 500 Internal Server Error, 404 Not Found)
                _logger.LogWarning("SMS HTTP request failed for {Number}. HTTP Status: {StatusCode}. Body: {Body}",
                    cleanNumber, response.StatusCode, responseBody);

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception occurred while sending SMS to {Number}", mobileNumber);
                return false;
            }
        }

        // Helper method to translate gateway codes into readable logs so you aren't guessing
        private void LogSmsApiError(string mobileNumber, string responseBody)
        {
            string errorMessage = "Unknown API Error";

            if (responseBody.Contains("1001")) errorMessage = "Invalid Number";
            else if (responseBody.Contains("1002")) errorMessage = "Sender ID not correct or disabled";
            else if (responseBody.Contains("1003")) errorMessage = "Missing required fields";
            else if (responseBody.Contains("1005")) errorMessage = "Internal Gateway Error";
            else if (responseBody.Contains("1006") || responseBody.Contains("1007")) errorMessage = "Insufficient Balance or Validity";
            else if (responseBody.Contains("1011")) errorMessage = "User ID not found";
            else if (responseBody.Contains("1012")) errorMessage = "Masking SMS must be sent in Bengali";
            else if (responseBody.Contains("1031")) errorMessage = "Account Not Verified. Contact Admin.";
            else if (responseBody.Contains("1032")) errorMessage = "Server IP not whitelisted in BulkSMSBD dashboard";

            _logger.LogError("SMS failed to send to {Number}. Reason: {ErrorMessage}. Raw API Response: {ResponseBody}",
                mobileNumber, errorMessage, responseBody);
        }
    }
}
