using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class PurchaseReturnItem
    {
        [Key]
        public int PurchaseReturnItemId { get; set; }

        [Required]
        public int PurchaseReturnId { get; set; }
        public PurchaseReturn? PurchaseReturn { get; set; }

        [Required]
        public int PurchaseItemId { get; set; }
        public PurchaseItem? PurchaseItem { get; set; }

        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxPercent { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPercent { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if this return was for a specific variant
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (copied from original purchase)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        // ============================================
        // SERIAL NUMBER SUPPORT
        // ============================================

        /// <summary>
        /// JSON array of serial numbers being returned for this line item.
        /// </summary>
        public string? SerialNumbersJson { get; set; }
    }
}
