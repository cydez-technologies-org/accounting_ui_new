using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// A shop's own payment gateway account (Razorpay), used to take online payments for
    /// website orders. Money goes straight to the shop; Interface360 never holds it.
    ///
    /// BranchId null = the store's default account, used by every branch that has no account
    /// of its own. A branch can connect its own account instead (e.g. a separate bank account).
    ///
    /// Secrets are stored encrypted. When a branch connects a different account (another
    /// Key ID), the old row is kept with IsActive = false so payments started with it can
    /// still be verified and refunded.
    /// </summary>
    public class PaymentGatewayAccount
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        /// <summary>Null for the store's default account.</summary>
        public int? BranchId { get; set; }

        [Required, MaxLength(20)]
        public string Provider { get; set; } = PaymentGatewayProvider.Razorpay;

        /// <summary>Public key, e.g. rzp_live_XXXXXXXX. Safe to send to the website.</summary>
        [Required, MaxLength(60)]
        public string KeyId { get; set; } = string.Empty;

        /// <summary>Key Secret, encrypted. Never sent to any client.</summary>
        [Required, MaxLength(600)]
        public string KeySecretEncrypted { get; set; } = string.Empty;

        /// <summary>Last 4 characters of the Key Secret, to show "••••1234" in the app.</summary>
        [MaxLength(4)]
        public string? KeySecretLast4 { get; set; }

        /// <summary>
        /// Random token in this account's webhook address. Branches of one store that use the
        /// same Razorpay account share it, so the shop sets the webhook up only once.
        /// </summary>
        [Required, MaxLength(64)]
        public string WebhookToken { get; set; } = string.Empty;

        /// <summary>Webhook secret the shop pastes into Razorpay, encrypted.</summary>
        [Required, MaxLength(600)]
        public string WebhookSecretEncrypted { get; set; } = string.Empty;

        /// <summary>True for rzp_live_ keys (real money), false for rzp_test_ keys.</summary>
        public bool IsLiveMode { get; set; }

        /// <summary>The current account of the store or branch. Replaced or disconnected accounts are false.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>When Razorpay last accepted these keys.</summary>
        public DateTime? VerifiedAt { get; set; }

        /// <summary>When a correctly signed webhook last arrived for this account.</summary>
        public DateTime? LastWebhookAt { get; set; }

        [MaxLength(450)]
        public string? UpdatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime? DisconnectedAt { get; set; }

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }

    public static class PaymentGatewayProvider
    {
        public const string Razorpay = "Razorpay";
    }
}
