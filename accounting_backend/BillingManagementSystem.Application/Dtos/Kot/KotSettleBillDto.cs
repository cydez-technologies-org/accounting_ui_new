using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Kot
{
    /// <summary>
    /// DTO for settling KOT bills — processes payment, deducts stock, creates journal entries.
    /// Accepts one or more KOT IDs (for merging multiple KOTs into a single invoice).
    /// Cash counter can remove items if there's an issue with food before settling.
    /// </summary>
    public class KotSettleBillDto
    {
        /// <summary>
        /// One or more KOT IDs to settle into a single invoice.
        /// </summary>
        public required List<int> KotIds { get; set; }

        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }

        /// <summary>
        /// "Cash", "Card", "UPI", "Credit", "Other"
        /// </summary>
        public required string PaymentMethod { get; set; }

        /// <summary>
        /// For split payments when PaymentMethod = "Other"
        /// </summary>
        public List<KotPaymentDetailDto>? PaymentDetails { get; set; }

        public decimal CashGiven { get; set; }

        [JsonPropertyName("billDate")]
        public DateTime BillDates { get; set; }

        public string? TaxType { get; set; }

        /// <summary>
        /// Invoice-level discount percentage (0-100). Applied after all item calculations.
        /// </summary>
        public decimal? InvoiceDiscountPercent { get; set; }

        /// <summary>
        /// Optional. KOT item IDs to remove/exclude from the bill (e.g., food issue).
        /// These items will be cancelled with the given reason before processing payment.
        /// </summary>
        public List<SettleRemoveItemDto>? RemoveItems { get; set; }
    }

    /// <summary>
    /// Item to remove/cancel at settlement time (food issue, wrong order, etc.)
    /// </summary>
    public class SettleRemoveItemDto
    {
        /// <summary>
        /// KOT item ID to remove
        /// </summary>
        public int KotItemId { get; set; }

        /// <summary>
        /// Quantity to remove. If null or >= item quantity, the entire item is removed.
        /// </summary>
        public decimal? Quantity { get; set; }

        /// <summary>
        /// Reason for removal (e.g., "Food quality issue", "Wrong order")
        /// </summary>
        public string? Reason { get; set; }
    }
}
