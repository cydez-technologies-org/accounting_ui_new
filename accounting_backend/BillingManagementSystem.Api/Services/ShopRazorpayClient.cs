using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Talks to Razorpay with a shop's own keys, passed in on every call.
    ///
    /// Not the Razorpay .NET SDK: the SDK keeps one key and secret per process (static fields,
    /// used by the subscription RazorpayService), so two shops paying at once could be checked
    /// with each other's secret.
    /// </summary>
    public class ShopRazorpayClient(IHttpClientFactory httpFactory, IConfiguration config, ILogger<ShopRazorpayClient> logger)
    {
        /// <summary>Razorpay API; Payments:RazorpayApiUrl overrides it only for local testing against a fake server.</summary>
        private string BaseUrl => (config["Payments:RazorpayApiUrl"] is { Length: > 0 } url ? url.TrimEnd('/') : "https://api.razorpay.com/v1") + "/";

        public enum KeyCheck { Valid, Rejected, Unreachable }

        /// <summary>Checks that Razorpay accepts the keys, with a harmless read (latest order).</summary>
        public async Task<KeyCheck> CheckKeysAsync(string keyId, string keySecret, CancellationToken ct = default)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + "orders?count=1");
                request.Headers.Authorization = Basic(keyId, keySecret);
                using var response = await Http().SendAsync(request, ct);
                if (response.IsSuccessStatusCode) return KeyCheck.Valid;
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return KeyCheck.Rejected;
                logger.LogWarning("Razorpay key check for {KeyId} returned {Status}", keyId, (int)response.StatusCode);
                return KeyCheck.Unreachable;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                logger.LogWarning(e, "Razorpay key check for {KeyId} failed", keyId);
                return KeyCheck.Unreachable;
            }
        }

        /// <summary>Signature Razorpay returns to the browser after payment: HMAC-SHA256(orderId|paymentId, keySecret).</summary>
        public static bool IsPaymentSignatureValid(string orderId, string paymentId, string signature, string keySecret) =>
            SignatureMatches($"{orderId}|{paymentId}", signature, keySecret);

        /// <summary>Webhook header X-Razorpay-Signature: HMAC-SHA256(raw body, webhookSecret).</summary>
        public static bool IsWebhookSignatureValid(string rawBody, string signature, string webhookSecret) =>
            SignatureMatches(rawBody, signature, webhookSecret);

        private static bool SignatureMatches(string payload, string signature, string secret)
        {
            if (string.IsNullOrEmpty(signature) || string.IsNullOrEmpty(secret)) return false;
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
        }

        private HttpClient Http()
        {
            var http = httpFactory.CreateClient(nameof(ShopRazorpayClient));
            http.Timeout = TimeSpan.FromSeconds(20);
            return http;
        }

        private static AuthenticationHeaderValue Basic(string keyId, string keySecret) =>
            new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{keyId}:{keySecret}")));
    }
}
