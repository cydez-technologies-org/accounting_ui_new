using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class RentalSalePaymentDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int RentalSaleHeaderId { get; set; }

        [ForeignKey("RentalSaleHeaderId")]
        public virtual RentalSaleHeader RentalSaleHeader { get; set; } = null!;

        [Required]
        [MaxLength(50)]
        public required string PaymentMethod { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        /// <summary>
        /// "advance" or "final" to distinguish advance payments from final payments
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string PaymentType { get; set; } = "advance";
    }
}
