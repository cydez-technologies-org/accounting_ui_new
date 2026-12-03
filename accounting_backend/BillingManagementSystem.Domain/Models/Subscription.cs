using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Subscription
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey("UserId")]
        public virtual ApplicationUser? User { get; set; }

        /// <summary>
        /// The store this subscription belongs to (kept for backward compat).
        /// </summary>
        public int? StoreId { get; set; }

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        /// <summary>
        /// The branch this subscription is tied to.
        /// Each branch has its own independent subscription.
        /// </summary>
        public int? BranchId { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }

        public int? PlanId { get; set; } // null for trial subscriptions

        [ForeignKey("PlanId")]
        public virtual Plan? Plan { get; set; }

        [MaxLength(100)]
        public string? RazorpayOrderId { get; set; }

        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "queued"; // trial, active, queued, expired, cancelled

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime? ActivatedAt { get; set; }

        public DateTime? ExpiredAt { get; set; }

        /// <summary>
        /// Device ID locked to this subscription (only used for Offline plans).
        /// </summary>
        [MaxLength(200)]
        public string? DeviceId { get; set; }
    }
}
