using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class UpdateKeyTransactionDto
    {
        [Required]
        [Range(0, double.MaxValue, ErrorMessage = "Amount must be zero or positive")]
        public decimal AmountPaid { get; set; }

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Must have at least 1 key")]
        public int NumberOfKeys { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}
