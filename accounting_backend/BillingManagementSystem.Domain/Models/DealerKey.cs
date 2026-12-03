using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Represents an individual key with a unique code issued to a dealer.
    /// Each key is linked to a KeyTransaction (the issuance event).
    /// </summary>
    public class DealerKey
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Unique key code (e.g., "BLX-A1B2C3D4")
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string KeyCode { get; set; } = string.Empty;

        [Required]
        public int DealerId { get; set; }

        /// <summary>
        /// The transaction in which this key was issued
        /// </summary>
        [Required]
        public int KeyTransactionId { get; set; }

        /// <summary>
        /// Whether this key has been used/consumed
        /// </summary>
        public bool IsUsed { get; set; } = false;

        /// <summary>
        /// The KeyUsage record that consumed this key (null if not yet used)
        /// </summary>
        public int? KeyUsageId { get; set; }

        /// <summary>
        /// The plan this key is associated with (inherited from KeyTransaction)
        /// </summary>
        public int? PlanId { get; set; }

        /// <summary>
        /// Type of key: "Commercial" or "Promotional" (inherited from KeyTransaction)
        /// </summary>
        [MaxLength(20)]
        public string KeyType { get; set; } = "Commercial";

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? UsedAt { get; set; }

        // Navigation properties
        [ForeignKey("DealerId")]
        public virtual Dealer Dealer { get; set; } = null!;

        [ForeignKey("KeyTransactionId")]
        public virtual KeyTransaction KeyTransaction { get; set; } = null!;

        [ForeignKey("PlanId")]
        public virtual Plan? Plan { get; set; }

        [ForeignKey("KeyUsageId")]
        public virtual KeyUsage? KeyUsage { get; set; }
    }
}
