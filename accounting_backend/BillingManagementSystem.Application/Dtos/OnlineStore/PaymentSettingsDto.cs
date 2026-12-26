using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    /// <summary>Keys the shop copies from Razorpay Dashboard → Account &amp; Settings → API Keys.</summary>
    public class ConnectRazorpayDto
    {
        [Required, MaxLength(60)]
        public string KeyId { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string KeySecret { get; set; } = string.Empty;
    }

    public static class PaymentAccountSource
    {
        /// <summary>The store's default account (used by branches without their own).</summary>
        public const string StoreDefault = "StoreDefault";

        /// <summary>The branch's own account.</summary>
        public const string Branch = "Branch";

        /// <summary>No account: the branch can't take online payments.</summary>
        public const string None = "None";
    }

    /// <summary>
    /// Online payment setup of the store default or of one branch, as the shop admin sees it.
    /// Never contains the Key Secret.
    /// </summary>
    public class PaymentSettingsDto
    {
        /// <summary>"StoreDefault" or "Branch": which account these settings are about.</summary>
        public string Scope { get; set; } = PaymentAccountSource.Branch;

        /// <summary>Null for the store default.</summary>
        public int? BranchId { get; set; }

        /// <summary>False when the server has no encryption key yet; the app should say payments can't be set up.</summary>
        public bool ServerReady { get; set; }

        /// <summary>This scope has its own account (for a branch: its own, not the store default).</summary>
        public bool Connected { get; set; }
        public string Provider { get; set; } = "Razorpay";
        public string? KeyId { get; set; }

        /// <summary>"••••1234"</summary>
        public string? KeySecretMasked { get; set; }

        /// <summary>"Live" (real money) or "Test".</summary>
        public string? Mode { get; set; }

        public DateTime? VerifiedAt { get; set; }

        /// <summary>Branch only: it has no account of its own and takes payments with the store's default account.</summary>
        public bool UsesStoreDefault { get; set; }
        public string? StoreDefaultKeyId { get; set; }
        public string? StoreDefaultMode { get; set; }

        // Webhook fields stay empty until the webhook endpoint is live.

        /// <summary>Address to add in Razorpay Dashboard → Webhooks.</summary>
        public string? WebhookUrl { get; set; }

        /// <summary>
        /// Secret to paste in the same webhook form. Only in the response that created it
        /// (connect or regenerate); null afterwards. Lost it? Regenerate.
        /// </summary>
        public string? WebhookSecret { get; set; }

        /// <summary>A webhook secret exists for this account (it is never shown again).</summary>
        public bool WebhookSecretSet { get; set; }

        /// <summary>Events to tick in the webhook form.</summary>
        public List<string> WebhookEvents { get; set; } = new();

        /// <summary>When a correctly signed webhook last arrived; null means the webhook isn't working yet.</summary>
        public DateTime? LastWebhookAt { get; set; }

        /// <summary>Branch only: the "Accept online payment" switch in online store settings.</summary>
        public bool AcceptOnlinePayment { get; set; }

        /// <summary>
        /// Branch: customers can pay online there (switch on, and its own or the store default
        /// account works). Store default: the default account works.
        /// </summary>
        public bool OnlinePaymentReady { get; set; }

        /// <summary>Things the shop should fix, in plain words.</summary>
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>Payments screen: the store default, and which account each branch uses.</summary>
    public class PaymentOverviewDto
    {
        public PaymentSettingsDto StoreDefault { get; set; } = new();
        public List<BranchPaymentSummaryDto> Branches { get; set; } = new();
    }

    public class BranchPaymentSummaryDto
    {
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;

        /// <summary>"Branch" (own account), "StoreDefault" or "None".</summary>
        public string Source { get; set; } = PaymentAccountSource.None;

        /// <summary>Key ID of the account that takes this branch's payments.</summary>
        public string? KeyId { get; set; }
        public string? Mode { get; set; }
        public bool AcceptOnlinePayment { get; set; }
        public bool OnlinePaymentReady { get; set; }
    }
}
