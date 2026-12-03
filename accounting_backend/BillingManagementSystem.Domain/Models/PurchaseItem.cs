using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Models
{ 
    public class PurchaseItem
    {
        [Key]
        public int PurchaseItemId { get; set; }

        [Required]
        public int PurchaseId { get; set; }
        public PurchaseHeader? PurchaseHeader { get; set; }

        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        /// <summary>
        /// Purchase rate entered by user
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        /// <summary>
        /// Sales rate to update in item
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal SaleRate { get; set; }

        /// <summary>
        /// MRP to update in item
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal MRP { get; set; }

        /// <summary>
        /// Cost (base rate without GST when inclusive, or same as rate when exclusive)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Cost { get; set; }

        /// <summary>
        /// Cost inclusive of GST
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostInc { get; set; }

        /// <summary>
        /// Gross amount = Cost * Quantity
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Gross { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxPercent { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPercent { get; set; } = 0m;

        /// <summary>
        /// Discount amount = Gross * DiscountPercent / 100
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; } = 0m;

        /// <summary>
        /// Line total = Gross - DiscountAmount + TaxAmount (or just CostInc * Quantity when purchaseTaxInclusive)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }

        // Batch tracking for profit/loss calculation
        [MaxLength(50)]
        public string? BatchNo { get; set; }

        public DateTime? ReceivedDate { get; set; }

        /// <summary>
        /// Whether the sale rate includes GST
        /// </summary>
        public bool SaleTaxInclusive { get; set; } = false;

        /// <summary>
        /// Whether the purchase rate includes GST
        /// </summary>
        public bool PurchaseTaxInclusive { get; set; } = false;

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if this purchase was for a specific variant
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (stored for stock reversal)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// JSON array of serial numbers captured for this purchase line.
        /// </summary>
        public string? SerialNumbersJson { get; set; }
    }
}
