using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class QuotationAdvancePayment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int QuotationId { get; set; }
        public QuotationHeader? QuotationHeader { get; set; }

        [Required]
        [MaxLength(100)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
    }
}
