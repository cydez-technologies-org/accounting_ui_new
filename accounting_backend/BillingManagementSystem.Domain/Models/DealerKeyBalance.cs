using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class DealerKeyBalance
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Unique display key identifier per dealer
        /// (e.g., "KEY-00001")
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string KeyId { get; set; } = string.Empty;

        [Required]
        public int DealerId { get; set; }

        /// <summary>
        /// Cumulative total keys purchased across all transactions
        /// </summary>
        public int TotalKeysPurchased { get; set; }

        /// <summary>
        /// Cumulative total keys used (deducted via Cash payments)
        /// </summary>
        public int TotalKeysUsed { get; set; }

        /// <summary>
        /// Current available balance = TotalKeysPurchased - TotalKeysUsed
        /// </summary>
        public int AvailableKeys { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        // Navigation
        [ForeignKey("DealerId")]
        public virtual Dealer Dealer { get; set; } = null!;
    }
}
