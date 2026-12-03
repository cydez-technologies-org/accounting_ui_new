using BillingManagementSystem.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class KotItem
    {
        [Key]
        public int Id { get; set; }

        public int KotHeaderId { get; set; }

        [ForeignKey("KotHeaderId")]
        public virtual KotHeader KotHeader { get; set; } = null!;

        public int ItemId { get; set; }
        public virtual Item Item { get; set; } = null!;

        [Column(TypeName = "decimal(18,3)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPercent { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxPercent { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Column(TypeName = "nvarchar(20)")]
        public string? GstType { get; set; }

        public int? VariantId { get; set; }
        public virtual ItemVariant? Variant { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        [Column(TypeName = "nvarchar(100)")]
        public string? VariantName { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        [MaxLength(50)]
        public string? KotBatch { get; set; }

        public KotItemStatus Status { get; set; } = KotItemStatus.Pending;

        public DateTime CreatedAt { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal CancelledQuantity { get; set; }

        [MaxLength(500)]
        public string? CancelReason { get; set; }
    }
}
