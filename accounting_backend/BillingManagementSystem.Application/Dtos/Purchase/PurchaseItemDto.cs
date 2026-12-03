using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseItemDto
    {
        public int PurchaseItemId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ItemImageUrl { get; set; }
        public string ItemCode { get; set; } = string.Empty;

        // ============================================
        // ITEM MASTER SNAPSHOT (read-only, additive)
        // ============================================
        public string? CategoryName { get; set; }
        public string? BaseUnit { get; set; }
        public decimal Stock { get; set; }
        public decimal GstInSalesRate { get; set; }
        public decimal GstInPurchaseRate { get; set; }
        public decimal SaleValue { get; set; }
        public decimal CostValue { get; set; }
        public string? RegionalName { get; set; }
        public string? Barcode { get; set; }
        
        // Quantity Tracking
        public decimal Quantity { get; set; } // Original purchase quantity
        public decimal ReturnedQuantity { get; set; } = 0m; // Quantity returned (for quick reference)
        public decimal AvailableQuantity { get; set; } // Quantity - ReturnedQuantity
        
        /// <summary>
        /// Purchase rate entered by user
        /// </summary>
        public decimal Rate { get; set; }

        /// <summary>
        /// Sales rate
        /// </summary>
        public decimal SaleRate { get; set; }

        /// <summary>
        /// MRP
        /// </summary>
        public decimal MRP { get; set; }

        /// <summary>
        /// Cost (base rate without GST when inclusive, or same as rate when exclusive)
        /// </summary>
        public decimal Cost { get; set; }

        /// <summary>
        /// Cost inclusive of GST
        /// </summary>
        public decimal CostInc { get; set; }

        /// <summary>
        /// Gross amount = Cost * Quantity
        /// </summary>
        public decimal Gross { get; set; }

        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }

        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public string TaxType { get; set; } = string.Empty; // GST / IGST / VAT / NonTax
        
        /// <summary>
        /// Line total
        /// </summary>
        public decimal LineTotal { get; set; }

        // Batch tracking for profit/loss calculation
        public string? BatchNo { get; set; }
        public DateTime? ReceivedDate { get; set; }

        /// <summary>
        /// Whether the sale rate includes GST
        /// </summary>
        public bool SaleTaxInclusive { get; set; }

        /// <summary>
        /// Whether the purchase rate includes GST
        /// </summary>
        public bool PurchaseTaxInclusive { get; set; }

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
        /// Whether the item is tracked by serial numbers.
        /// </summary>
        public bool SerialNumberAvailable { get; set; }

        /// <summary>
        /// Serial numbers captured for this purchase line.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }
    }
}
