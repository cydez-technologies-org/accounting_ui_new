using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class PaymentDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int SalesHeaderId { get; set; }

        [ForeignKey("SalesHeaderId")]
        public virtual SalesHeader SalesHeader { get; set; }

        [Required]
        [MaxLength(50)]
        public required string PaymentMethod { get; set; } // "Cash", "Card", "UPI", etc.

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
    }
}
