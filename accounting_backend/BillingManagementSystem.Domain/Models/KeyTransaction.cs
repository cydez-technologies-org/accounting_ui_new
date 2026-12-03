using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class KeyTransaction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int DealerId { get; set; }

        [Required]
        public int DistributorId { get; set; }

        [Required]
        public decimal AmountPaid { get; set; }

        /// <summary>
        /// Number of keys issued in this transaction (independent of amount)
        /// </summary>
        [Required]
        public int KeysPurchased { get; set; }

        [MaxLength(50)]
        public string? TransactionId { get; set; } // Display ID like "KT-001"

        [MaxLength(500)]
        public string? Notes { get; set; }

        /// <summary>
        /// Type of key: "Commercial" or "Promotional"
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string KeyType { get; set; } = "Commercial";

        /// <summary>
        /// The plan these keys are associated with (from distributor's plan catalog)
        /// </summary>
        public int? PlanId { get; set; }

        // Audit fields
        public DateTime TransactionDate { get; set; } = DateTimeHelper.IndianNow;
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }

        // Navigation properties
        public Dealer? Dealer { get; set; }
        public Distributor? Distributor { get; set; }
        public virtual Plan? Plan { get; set; }
        public virtual ICollection<DealerKey>? DealerKeys { get; set; }
    }
}
