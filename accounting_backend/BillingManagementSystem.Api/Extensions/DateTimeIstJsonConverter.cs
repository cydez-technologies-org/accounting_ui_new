using System.Text.Json;
using System.Text.Json.Serialization;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Api.Extensions
{
    /// <summary>
    /// Serializes DateTime values with the store's timezone offset so clients
    /// always receive unambiguous local timestamps (e.g. "2026-07-13T10:30:00+04:00" for Oman).
    /// Falls back to IST (+05:30) when no tenant context is available.
    /// All DateTime values stored in the DB are already in the store's local time via DateTimeHelper.Now().
    /// </summary>
    public class DateTimeIstJsonConverter : JsonConverter<DateTime>
    {
        private static readonly TimeSpan IstOffset = new TimeSpan(5, 30, 0);

        // Static accessor set once at app startup
        internal static IHttpContextAccessor? HttpContextAccessor { get; set; }

        private TimeSpan GetCurrentOffset()
        {
            var tenantService = HttpContextAccessor?.HttpContext?.RequestServices?.GetService(typeof(ITenantService)) as ITenantService;
            var countryCode = tenantService?.GetCountryCode();
            return DateTimeHelper.GetOffsetForCountry(countryCode);
        }

        private string GetOffsetString(TimeSpan offset)
        {
            var sign = offset >= TimeSpan.Zero ? "+" : "-";
            var abs = offset.Duration();
            return $"{sign}{abs.Hours:D2}:{abs.Minutes:D2}";
        }

        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                var raw = reader.GetString();
                if (string.IsNullOrEmpty(raw))
                    return default;

                var currentOffset = GetCurrentOffset();

                if (DateTimeOffset.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var dto))
                {
                    // If input has explicit timezone (Z or +/-offset), convert to store's local time
                    if (HasExplicitTimezone(raw))
                        return dto.ToOffset(currentOffset).DateTime;
                    // No explicit timezone — treat as local time already
                    return dto.DateTime;
                }
                if (DateTime.TryParse(raw, out var dt))
                    return dt;
            }
            return reader.GetDateTime();
        }

        private static bool HasExplicitTimezone(string s)
        {
            if (s.EndsWith("Z", StringComparison.OrdinalIgnoreCase)) return true;
            if (s.Length < 6) return false;
            var tail = s.AsSpan(s.Length - 6);
            return (tail[0] == '+' || tail[0] == '-') && tail[3] == ':';
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            // Handle DateTime.MinValue and other edge cases
            if (value <= DateTime.MinValue.AddDays(1))
            {
                writer.WriteNullValue();
                return;
            }

            // Output with the store's timezone offset
            var offset = GetCurrentOffset();
            var normalized = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
            var localOffset = new DateTimeOffset(normalized, offset);
            writer.WriteStringValue(localOffset.ToString($"yyyy-MM-dd'T'HH:mm:ss{GetOffsetString(offset)}"));
        }
    }

}
