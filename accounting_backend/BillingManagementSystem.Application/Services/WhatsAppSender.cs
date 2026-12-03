using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using BillingManagementSystem.Application.Services.Interfaces;

namespace BillingManagementSystem.Application.Services
{
    public class WhatsAppSender : IWhatsAppSender
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ILogger<WhatsAppSender> _logger;

        public WhatsAppSender(HttpClient httpClient, IConfiguration config, ILogger<WhatsAppSender> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _logger = logger;
        }

        public async Task<bool> SendOtpAsync(string phoneNumber, string userName, string otp, string? countryCode = null)
        {
            var apiKey = _config["WhatsApp:ApiKey"];
            var templateName = _config["WhatsApp:TemplateName"] ?? "interface_360";
            var languageCode = _config["WhatsApp:LanguageCode"] ?? "en";
            var apiUrl = _config["WhatsApp:ApiUrl"];

            if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(apiUrl))
            {
                _logger.LogError("WhatsApp API configuration is missing.");
                return false;
            }

            var formattedPhone = FormatPhoneNumber(phoneNumber, countryCode);

            var payload = new Dictionary<string, object>
            {
                ["messaging_product"] = "whatsapp",
                ["recipient_type"] = "individual",
                ["to"] = formattedPhone,
                ["type"] = "template",
                ["template"] = new Dictionary<string, object>
                {
                    ["name"] = templateName,
                    ["language"] = new { code = languageCode },
                    ["components"] = new object[]
                    {
                        new Dictionary<string, object>
                        {
                            ["type"] = "body",
                            ["parameters"] = new object[]
                            {
                                new { type = "text", text = otp }
                            }
                        },
                        new Dictionary<string, object>
                        {
                            ["type"] = "button",
                            ["sub_type"] = "url",
                            ["index"] = "0",
                            ["parameters"] = new object[]
                            {
                                new { type = "text", text = otp }
                            }
                        }
                    }
                }
            };

            try
            {
                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

                var response = await _httpClient.PostAsync(apiUrl, content);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("WhatsApp OTP sent successfully to {Phone}", formattedPhone);
                    return true;
                }

                _logger.LogError("WhatsApp API error: {StatusCode} - {Response}", response.StatusCode, responseBody);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send WhatsApp OTP to {Phone}", formattedPhone);
                return false;
            }
        }

        private static readonly Dictionary<string, string> DialCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["IN"] = "91",
            ["AE"] = "971",
            ["GB"] = "44",
            ["US"] = "1",
            ["AU"] = "61",
            ["SG"] = "65",
            ["MY"] = "60",
            ["SA"] = "966",
            ["QA"] = "974",
            ["KW"] = "965",
            ["BH"] = "973",
            ["OM"] = "968",
        };

        public static string FormatPhoneNumber(string phone, string? countryCode = null)
        {
            // Remove spaces, dashes, plus signs
            phone = phone.Replace(" ", "").Replace("-", "").Replace("+", "");

            // Strip leading 0 (common in UAE: 0501234567 → 501234567)
            if (phone.StartsWith("0"))
                phone = phone.Substring(1);

            // If already has a known dial code prefix, return as-is
            foreach (var dialCode in DialCodes.Values)
                if (phone.StartsWith(dialCode))
                    return phone;

            // Prepend dial code based on country, default to India (91)
            var code = (!string.IsNullOrWhiteSpace(countryCode) && DialCodes.TryGetValue(countryCode, out var dc))
                ? dc : "91";

            return code + phone;
        }
    }
}
