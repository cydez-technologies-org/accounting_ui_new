using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class KotSaleDto
    {
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? BranchId { get; set; }
        public int? OrderTypeId { get; set; }
        public required List<KotSaleItemDto> Items { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }

        /// <summary>
        /// Optional delivery charge added on top of Total (defaults to 0).
        /// </summary>
        public decimal DeliveryCharge { get; set; }
        [JsonPropertyName("billDate")]
        public DateTime BillDates { get; set; }
        public string? TaxType { get; set; }
        public decimal? InvoiceDiscountPercent { get; set; }
        public string? KotNote { get; set; }

        // Payment fields — required for Quick Bill, optional for Generate KOT
        public string? PaymentMethod { get; set; }
        public List<KotPaymentDetailDto>? PaymentDetails { get; set; }
        public decimal CashGiven { get; set; }
        public int? RoomId { get; set; }
    }

    public class KotSaleItemDto
    {
        public int ItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal? DiscountPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public int? VariantId { get; set; }
        public decimal? Multiplier { get; set; }
        public string? Note { get; set; }
    }

    public class KotPaymentDetailDto
    {
        public required string PaymentMethod { get; set; }
        public decimal Amount { get; set; }
    }

}
