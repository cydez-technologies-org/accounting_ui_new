using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Maps an ApplicationUser to either a Dealer (Store) or an Executive the dealer manages.
    /// Exactly one of StoreId or ExecutiveId should be set.
    /// </summary>
    public class DealerUserAssignment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public required string UserId { get; set; } 

        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        [Required]
        public int DealerId { get; set; }

        [ForeignKey("DealerId")]
        public Dealer Dealer { get; set; } = null!;

        /// <summary>
        /// Executive the user belongs to (set when the dealer assigns the user under a specific executive).
        /// </summary>
        public int? ExecutiveId { get; set; }

        [ForeignKey("ExecutiveId")]
        public Executive? Executive { get; set; }

        /// <summary>
        /// Optional subscription plan identifier chosen for the customer.
        /// </summary>
        public int? PlanId { get; set; }

        /// <summary>
        /// Total cost charged for onboarding this user (used for key deduction when Cash).
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCost { get; set; } = 0;

        /// <summary>
        /// Payment mode: "Cash" or "OnlinePayment".
        /// If Cash, keys are deducted from the dealer based on TotalCost.
        /// If OnlinePayment, no key deduction.
        /// </summary>
        [MaxLength(20)]
        public string? PaymentMode { get; set; }

        /// <summary>
        /// Subscription status: "Trial", "Active", "Expired"
        /// </summary>
        [MaxLength(20)]
        public string SubscriptionStatus { get; set; } = "Trial";

        /// <summary>
        /// When the 7-day trial period started
        /// </summary>
        public DateTime TrialStartDate { get; set; } = DateTimeHelper.IndianNow;

        /// <summary>
        /// When the 7-day trial period ends
        /// </summary>
        public DateTime TrialEndDate { get; set; } = DateTimeHelper.IndianNow.AddDays(7);

        /// <summary>
        /// When the subscription was activated using a key (null if still on trial)
        /// </summary>
        public DateTime? ActivatedAt { get; set; }

        /// <summary>
        /// When the 1-year subscription ends (null if not activated)
        /// </summary>
        public DateTime? SubscriptionEndDate { get; set; }

        /// <summary>
        /// The unique key code used to activate this subscription (null if trial)
        /// </summary>
        [MaxLength(20)]
        public string? ActivationKeyCode { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}