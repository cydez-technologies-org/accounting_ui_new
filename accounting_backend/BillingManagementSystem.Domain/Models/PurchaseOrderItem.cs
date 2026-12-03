using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class PurchaseOrderItem
    {
        [Key]
        public int PurchaseOrderItemId { get; set; }

        [Required]
        public int PurchaseOrderId { get; set; }
        public PurchaseOrderHeader? PurchaseOrderHeader { get; set; }

        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        /// <summary>
        /// Optional variant ID for items with variants
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }

        /// <summary>
        /// Multiplier for Qty variants (e.g., 0.5 for 500g of 1kg base)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Variant name for display (e.g., "250g", "Red - M")
        /// </summary>
        public string? VariantName { get; set; }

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
        /// Line total = Gross - DiscountAmount + TaxAmount
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }

        /// <summary>
        /// Whether the sale rate includes GST
        /// </summary>
        public bool SaleTaxInclusive { get; set; } = false;

        /// <summary>
        /// Whether the purchase rate includes GST
        /// </summary>
        public bool PurchaseTaxInclusive { get; set; } = false;
    }
}
