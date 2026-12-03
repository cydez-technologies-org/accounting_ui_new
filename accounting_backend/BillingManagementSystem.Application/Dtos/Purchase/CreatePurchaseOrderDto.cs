using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class CreatePurchaseOrderDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public int VendorId { get; set; }

        [Required]
        public DateTime OrderDate { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal GrandTotal { get; set; }

        [MaxLength(50)]
        public string? PaymentType { get; set; } // Cash / Credit (optional for order)

        [MaxLength(20)]
        public string? TaxType { get; set; } // GST / IGST / NonTax (optional for order)

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one order item is required")]
        public List<CreatePurchaseOrderItemDto> PurchaseOrderItems { get; set; } = new();
    }

    public class CreatePurchaseOrderItemDto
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
        /// Serial numbers for this item (required when item has serial tracking enabled).
        /// Used during convert-to-purchase.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }
    }
}
