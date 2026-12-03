using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class SalesReturnItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int SalesReturnHeaderId { get; set; }

        [ForeignKey("SalesReturnHeaderId")]
        public virtual SalesReturnHeader? SalesReturnHeader { get; set; }

        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        [Required]
        public decimal Quantity { get; set; }

        [Required]
        public decimal Rate { get; set; }

        [Required]
        public decimal Tax { get; set; }

        [Required]
        public decimal Amount { get; set; }

        /// <summary>
        /// Cost rate at the time of return (copied from original sale or current purchase rate)
        /// Used for accurate profit calculation
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostRate { get; set; } = 0m;

        [MaxLength(200)]
        public string? Reason { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if this return item was for a specific variant
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation (copied from original sale)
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
