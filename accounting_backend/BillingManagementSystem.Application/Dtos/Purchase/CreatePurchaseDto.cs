using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class CreatePurchaseDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public int VendorId { get; set; }

        [JsonIgnore]
        [MaxLength(100)]
        public string? InvoiceNumber { get; set; }

        [Required]
        public DateTime InvoiceDate { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }

        /// <summary>
        /// Overall invoice-level discount percentage (distinct from per-item DiscountPercent)
        /// </summary>
        [Range(0, 100, ErrorMessage = "Invoice discount percent must be between 0 and 100")]
        public decimal InvoiceDiscountPercentage { get; set; } = 0m;

        public decimal GrandTotal { get; set; }

        [Required]
        [MaxLength(50)]
        public string PaymentType { get; set; } = "Cash"; // Cash / Credit / Bank / UPI

        /// <summary>
        /// Tax type: GST (CGST+SGST), IGST, or NonTax
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST"; // GST / IGST / VAT / NonTax

        /// <summary>
        /// Purchase type: "purchase" or "localpurchase"
        /// </summary>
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
        public List<CreatePurchaseItemDto> PurchaseItems { get; set; } = new();
    }

    public class CreatePurchaseItemDto
    {
        [Required]
        public int ItemId { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
        public decimal Quantity { get; set; }

        /// <summary>
        /// Purchase rate per unit (user entered)
        /// </summary>
        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Rate must be greater than 0")]
        public decimal Rate { get; set; }

        /// <summary>
        /// Sales rate to update in item table
        /// </summary>
        [Required]
        public decimal SaleRate { get; set; }

        /// <summary>
        /// MRP to update in item table
        /// </summary>
        [Required]
        public decimal MRP { get; set; }

        /// <summary>
        /// Discount percentage on the item
        /// </summary>
        [Range(0, 100, ErrorMessage = "Discount percent must be between 0 and 100")]
        public decimal DiscountPercent { get; set; } = 0m;

        /// <summary>
        /// Whether the sale rate includes GST
        /// </summary>
        public bool SaleTaxInclusive { get; set; } = true;

        /// <summary>
        /// Whether the purchase rate includes GST
        /// </summary>
        public bool PurchaseTaxInclusive { get; set; } = false;

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if purchasing a specific variant
        /// </summary>
        public int? VariantId { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (e.g., 0.25 for 250g, 1 for 1kg)
        /// </summary>
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Variant name for display (e.g., "250g", "Red - M")
        /// </summary>
        public string? VariantName { get; set; }

        /// <summary>
        /// Serial numbers captured for this purchase line.
        /// Required when item serial tracking is enabled.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }
    }
}
