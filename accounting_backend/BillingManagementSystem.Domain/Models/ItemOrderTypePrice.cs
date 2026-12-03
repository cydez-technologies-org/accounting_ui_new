using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class ItemOrderTypePrice
    {
        [Key]
        public int Id { get; set; }

        public int ItemId { get; set; }

        [ForeignKey("ItemId")]
        public virtual Item Item { get; set; } = null!;

        /// <summary>
        /// Optional: for variant-level price overrides (Feature variants).
        /// Null means this is a parent item-level override.
        /// </summary>
        public int? VariantId { get; set; }

        [ForeignKey("VariantId")]
        public virtual ItemVariant? Variant { get; set; }

        public int OrderTypeId { get; set; }

        [ForeignKey("OrderTypeId")]
        public virtual OrderType OrderType { get; set; } = null!;

        [Column(TypeName = "decimal(18,2)")]
        public decimal SalesRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MRP { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [MaxLength(20)]
        public string? GSTType { get; set; }

        public bool SalesInclusive { get; set; } = false;

        // Multi-tenant
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
    }
}
