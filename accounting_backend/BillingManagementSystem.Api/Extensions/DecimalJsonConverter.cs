using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Api.Extensions
{
    public class DecimalJsonConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.GetDecimal();
        }

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        {
            // Normalize removes trailing zeros: 75.00 → 75, 1.50 → 1.5
            var normalized = value / 1.000000000000000000000000000000000m;
            writer.WriteNumberValue(normalized);
        }
    }
}
