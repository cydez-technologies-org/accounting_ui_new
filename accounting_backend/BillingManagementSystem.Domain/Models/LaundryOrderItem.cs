using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class LaundryOrderItem
    {
        public int Id { get; set; }
        public int LaundryOrderHeaderId { get; set; }
        public int? ItemId { get; set; }

        [MaxLength(200)]
        public string? ItemNameSnapshot { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        [ForeignKey("LaundryOrderHeaderId")]
        public virtual LaundryOrderHeader LaundryOrderHeader { get; set; } = null!;

        public virtual Item? Item { get; set; }
    }
}
