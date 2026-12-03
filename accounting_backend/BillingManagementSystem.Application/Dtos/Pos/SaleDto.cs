using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Pos
{

    public class SaleDto
    {
        public int? CustomerId { get; set; }

        /// <summary>
        /// Optional. Set this (instead of CustomerId) to make the sale to a vendor.
        /// CustomerId and VendorId cannot both be set.
        /// </summary>
        public int? VendorId { get; set; }

        public int? BranchId { get; set; } // Required for admin, optional for branch users
        public required List<SaleItemDto> Items { get; set; }
        public required string PaymentMethod { get; set; } // "Cash", "Card", "UPI", "Credit", "Other"
        public List<PaymentDetailDto>? PaymentDetails { get; set; } // For split payments when PaymentMethod = "Other"
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal CashGiven { get; set; } // Amount given by customer (for cash transactions)
        [JsonPropertyName("billDate")]
        public DateTime BillDates { get; set; }
        public string? TaxType { get; set; } // "GST", "IGST" or "VAT"
        
        /// <summary>
        /// Invoice-level discount percentage (0-100). Applied to the total after all item calculations.
        /// </summary>
        public decimal? InvoiceDiscountPercent { get; set; }

        /// <summary>
        /// Invoice items-level discount percentage (0-100).
        /// </summary>
        public decimal? InvoiceItemsDiscountPercent { get; set; }

        /// <summary>
        /// Optional. If this sale is converted from a quotation, pass the QuotationId.
        /// The corresponding quotation will be marked as converted.
        /// </summary>
        public int? QuotationId { get; set; }

        /// <summary>
        /// Sale type: "sale" (default) or "localsale". 
        /// "localsale" uses LocalSalesInvoice prefix/number from branch settings.
        /// </summary>
        public string? SaleType { get; set; }

        public string? StaffId { get; set; }

        // Optional transport/delivery details
        public string? TransportMode { get; set; }
        public string? VehicleNumber { get; set; }
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }

        /// <summary>Optional service charge amount for this sale.</summary>
        public decimal? ServiceCharge { get; set; }

        /// <summary>Selected ice production sub-rack ids for this sale (e.g. [165, 166, 167]).</summary>
        public List<int>? IceProductionRack { get; set; }
    }

    public class SaleItemDto
    {
        public int ItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }

        // Optional per-item discount (percentage). If omitted, treated as 0.
        public decimal? DiscountPercent { get; set; }

        // Per-item tax percentage (rate). If 0, item master tax percent can be used.
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }

        // GST Type: "Inclusive" or "Exclusive". If omitted, defaults to item master GstType.
        public string? GstType { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if selling a specific variant
        /// </summary>
        public int? VariantId { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (e.g., 0.25 for 250g, 1 for 1kg)
        /// If null or not provided, defaults to 1
        /// </summary>
        public decimal? Multiplier { get; set; }

        /// <summary>
        /// Staff/salesperson assigned to this item.
        /// </summary>
        public string? StaffId { get; set; }

        /// <summary>
        /// Serial numbers captured for this sale line.
        /// Required when item serial tracking is enabled.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }
    }

    public class PaymentDetailDto
    {
        public required string PaymentMethod { get; set; } // "Cash", "Card", "UPI", etc.
        public decimal Amount { get; set; }
        
    }
}