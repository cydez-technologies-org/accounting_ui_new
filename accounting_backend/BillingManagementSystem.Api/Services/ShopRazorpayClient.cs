using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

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

        /// <summary>A payment made for a Razorpay order. Amount is in paise. Status: created, authorized, captured, refunded or failed.</summary>
        public record OrderPayment(
            [property: JsonPropertyName("id")] string Id,
            [property: JsonPropertyName("amount")] long Amount,
            [property: JsonPropertyName("currency")] string Currency,
            [property: JsonPropertyName("status")] string Status);

        private record OrderCreated([property: JsonPropertyName("id")] string Id);
        private record PaymentList([property: JsonPropertyName("items")] List<OrderPayment> Items);

        /// <summary>Creates a Razorpay order, which can be paid only once. Returns its id, or null when it failed.</summary>
        public async Task<string?> CreateOrderAsync(string keyId, string keySecret, long amountPaise, string receipt, CancellationToken ct = default)
        {
            var created = await SendAsync<OrderCreated>(HttpMethod.Post, "orders", keyId, keySecret,
                new { amount = amountPaise, currency = "INR", receipt, payment_capture = 1 }, ct);
            return string.IsNullOrEmpty(created?.Id) ? null : created.Id;
        }

        /// <summary>The payments tried for an order, or null when Razorpay couldn't be asked.</summary>
        public async Task<List<OrderPayment>?> OrderPaymentsAsync(string keyId, string keySecret, string orderId, CancellationToken ct = default) =>
            (await SendAsync<PaymentList>(HttpMethod.Get, $"orders/{Uri.EscapeDataString(orderId)}/payments", keyId, keySecret, null, ct))?.Items;

        /// <summary>Takes a payment that is only authorized. True when it is captured.</summary>
        public async Task<bool> CaptureAsync(string keyId, string keySecret, string paymentId, long amountPaise, CancellationToken ct = default) =>
            (await SendAsync<OrderPayment>(HttpMethod.Post, $"payments/{Uri.EscapeDataString(paymentId)}/capture", keyId, keySecret,
                new { amount = amountPaise, currency = "INR" }, ct))?.Status == "captured";

        private async Task<T?> SendAsync<T>(HttpMethod method, string path, string keyId, string keySecret, object? body, CancellationToken ct) where T : class
        {
            try
            {
                using var request = new HttpRequestMessage(method, BaseUrl + path);
                request.Headers.Authorization = Basic(keyId, keySecret);
                if (body != null) request.Content = JsonContent.Create(body);
                using var response = await Http().SendAsync(request, ct);
                if (response.IsSuccessStatusCode) return await response.Content.ReadFromJsonAsync<T>(ct);
                logger.LogWarning("Razorpay {Method} {Path} for {KeyId} returned {Status}: {Body}",
                    method, path, keyId, (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
                return null;
            }
            catch (Exception e) when (e is HttpRequestException or JsonException || (e is TaskCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning(e, "Razorpay {Method} {Path} for {KeyId} failed", method, path, keyId);
                return null;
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
