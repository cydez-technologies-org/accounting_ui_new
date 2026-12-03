using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class CreateKeyTransactionDto
    {
        [Required]
        public int DealerId { get; set; }

        [Required]
        public int DistributorId { get; set; }

        [Required]
        [Range(0, double.MaxValue, ErrorMessage = "Amount must be zero or positive")]
        public decimal AmountPaid { get; set; }

        /// <summary>
        /// Number of keys to issue (independent of amount)
        /// </summary>
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Must issue at least 1 key")]
        public int NumberOfKeys { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        /// <summary>
        /// Type of key: "Commercial" or "Promotional". Defaults to "Commercial".
        /// Promotional keys are not added to billing when consumed.
        /// </summary>
        [MaxLength(20)]
        public string KeyType { get; set; } = "Commercial";

        /// <summary>
        /// Optional plan these keys are associated with (from distributor's plan catalog)
        /// </summary>
        public int? PlanId { get; set; }
    }
}
