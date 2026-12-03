using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class QuotationItem
    {
        [Key]
        public int QuotationItemId { get; set; }

        [Required]
        public int QuotationId { get; set; }
        public QuotationHeader? QuotationHeader { get; set; }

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

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
    }
}
