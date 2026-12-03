using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.PurchaseReturn
{
    public class PurchaseReturnItemDto
    {
        public int PurchaseReturnItemId { get; set; }
        public int PurchaseItemId { get; set; }
        
        // Item Details
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ItemImageUrl { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemCategory { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;

        // Variant Details
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Multiplier { get; set; } = 1;
        
        // Quantity Details
        public decimal PurchasedQuantity { get; set; } // Original purchase quantity
        public decimal ReturnedQuantity { get; set; } // Quantity being returned
        public decimal Rate { get; set; } // Unit price
        
        // Tax Details
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public bool PurchaseTaxInclusive { get; set; }
        
        // Discount Details
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }

        // Amount Calculation
        public decimal LineSubTotal { get; set; } // (ReturnedQuantity * Rate) - DiscountAmount
        public decimal LineTotal { get; set; } // LineSubTotal + TaxAmount
        
        // Return Reason
        public string? Reason { get; set; } // Damaged, Defective, Wrong Item, Wrong Quantity, etc.

        // Serial Numbers
        public List<string>? SerialNumbers { get; set; }
    }
}
