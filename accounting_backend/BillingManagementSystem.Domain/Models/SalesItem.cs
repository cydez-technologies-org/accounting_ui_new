using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class SalesItem
    {
        public int Id { get; set; }
        public int SalesHeaderId { get; set; }
        public int? ItemId { get; set; }

        /// <summary>
        /// Name used when ItemId is null (e.g. custom cake items with no master item record).
        /// </summary>
        [System.ComponentModel.DataAnnotations.MaxLength(200)]
        public string? CustomItemName { get; set; }
        
        [Column(TypeName = "decimal(18,3)")]
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }

        /// <summary>
        /// Item master SalesRate at time of sale. Updated to user-edited rate on invoice edit (PUT).
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal SalesRate { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPercent { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxPercent { get; set; } = 0m;

        public decimal Tax { get; set; }
        public decimal Amount { get; set; }

        /// <summary>
        /// Cost rate at the time of sale (weighted average purchase rate)
        /// Used for accurate profit calculation
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostRate { get; set; } = 0m;

        /// <summary>
        /// GST type at time of sale: "Inclusive" or "Exclusive"
        /// Preserved for historical accuracy even if item master changes later
        /// </summary>
        [Column(TypeName = "nvarchar(20)")]
        public string? GstType { get; set; }

        [ForeignKey("SalesHeaderId")]
        public virtual SalesHeader SalesHeader { get; set; }
        public virtual Item? Item { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if this sale was for a specific variant
        /// </summary>
        public int? VariantId { get; set; }
        public virtual ItemVariant? Variant { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (stored for returns)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Variant name for display on receipts
        /// </summary>
        [Column(TypeName = "nvarchar(100)")]
        public string? VariantName { get; set; }

        /// <summary>
        /// JSON array of serial numbers captured for this sale line.
        /// </summary>
        public string? SerialNumbersJson { get; set; }

        [System.ComponentModel.DataAnnotations.MaxLength(450)]
        public string? StaffId { get; set; }
    }
}
