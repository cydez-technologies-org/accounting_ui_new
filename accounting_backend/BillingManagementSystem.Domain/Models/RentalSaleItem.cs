using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class RentalSaleItem
    {
        public int Id { get; set; }
        public int RentalSaleHeaderId { get; set; }
        public int? ItemId { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPercent { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [MaxLength(20)]
        public string? GstType { get; set; }

        public int? VariantId { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        public string? SerialNumbersJson { get; set; }

        [ForeignKey("RentalSaleHeaderId")]
        public virtual RentalSaleHeader RentalSaleHeader { get; set; } = null!;

        public virtual Item? Item { get; set; }
        public virtual ItemVariant? Variant { get; set; }
    }
}
