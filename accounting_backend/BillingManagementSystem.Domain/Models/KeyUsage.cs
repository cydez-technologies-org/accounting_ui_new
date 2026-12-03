using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Tracks key deductions from a dealer when a user is onboarded with Cash payment.
    /// </summary>
    public class KeyUsage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int DealerId { get; set; }

        /// <summary>
        /// The DealerUserAssignment this key usage is linked to.
        /// </summary>
        [Required]
        public int DealerUserAssignmentId { get; set; }

        [Required]
        public int KeysUsed { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCost { get; set; }

        [Required]
        [MaxLength(20)]
        public required string PaymentMode { get; set; } // "Cash"

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public string? CreatedBy { get; set; }

        // Navigation properties
        public Dealer? Dealer { get; set; }
        public DealerUserAssignment? DealerUserAssignment { get; set; }
    }
}
