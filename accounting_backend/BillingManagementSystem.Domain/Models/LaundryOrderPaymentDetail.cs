using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class LaundryOrderPaymentDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LaundryOrderHeaderId { get; set; }

        [ForeignKey("LaundryOrderHeaderId")]
        public virtual LaundryOrderHeader LaundryOrderHeader { get; set; } = null!;

        [Required]
        [MaxLength(50)]
        public required string PaymentMethod { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(20)]
        public string PaymentType { get; set; } = "advance";
    }
}
