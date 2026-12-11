using System.Buffers;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    /// <summary>
    /// Textiles purchase: same as a normal purchase, but each line carries a barcode.
    /// A Feature variant is auto-created on the item for every new barcode
    /// (an existing variant of the same item with that barcode is reused).
    /// </summary>
    public class CreateTextilesPurchaseDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public int VendorId { get; set; }

        [Required]
        public DateTime InvoiceDate { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }

        [Range(0, 100, ErrorMessage = "Invoice discount percent must be between 0 and 100")]
        public decimal InvoiceDiscountPercentage { get; set; } = 0m;

        public decimal GrandTotal { get; set; }

        [Required]
        [MaxLength(50)]
        public string PaymentType { get; set; } = "Cash";

        [Required]
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST";

        [MaxLength(20)]
        public string PurchaseType { get; set; } = "purchase";

        public decimal OtherCharges { get; set; } = 0m;
        public decimal FreightCharges { get; set; } = 0m;

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(100)]
        public string? PurchaseNumber { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one purchase item is required")]
        public List<CreateTextilesPurchaseItemDto> PurchaseItems { get; set; } = new();

        public CreatePurchaseDto ToCreatePurchaseDto() => new()
        {
            BranchId = BranchId,
            VendorId = VendorId,
            InvoiceDate = InvoiceDate,
            SubTotal = SubTotal,
            TaxAmount = TaxAmount,
            DiscountAmount = DiscountAmount,
            InvoiceDiscountPercentage = InvoiceDiscountPercentage,
            GrandTotal = GrandTotal,
            PaymentType = PaymentType,
            TaxType = TaxType,
            PurchaseType = PurchaseType,
            OtherCharges = OtherCharges,
            FreightCharges = FreightCharges,
            Remarks = Remarks,
            PurchaseNumber = PurchaseNumber,
            PurchaseItems = PurchaseItems.Cast<CreatePurchaseItemDto>().ToList()
        };
    }

    public class CreateTextilesPurchaseItemDto : CreatePurchaseItemDto
    {
        /// <summary>
        /// Barcode for this piece/lot. Accepts a JSON number or string (1001 or "1001").
        /// When set, the line is booked against a Feature variant with this barcode,
        /// auto-created if it does not exist yet. VariantName defaults to the barcode.
        /// </summary>
        [MaxLength(100)]
        [JsonConverter(typeof(NumberOrStringJsonConverter))]
        public string? Barcode { get; set; }
    }

    /// <summary>
    /// Reads a JSON number or string into a string (e.g. 1001 -> "1001").
    /// </summary>
    public class NumberOrStringJsonConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.TokenType switch
            {
                JsonTokenType.Null => null,
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => Encoding.UTF8.GetString(
                    reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan.ToArray()),
                _ => throw new JsonException($"Unexpected token {reader.TokenType} for barcode.")
            };
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value == null) writer.WriteNullValue();
            else writer.WriteStringValue(value);
        }
    }
}
