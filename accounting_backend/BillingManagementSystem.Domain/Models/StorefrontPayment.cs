using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// One attempt to pay for a website order. The order itself (<see cref="BuyerOrder"/>) is created
    /// only when Razorpay confirms the money, from the snapshot kept here, so the shop never sees
    /// unpaid orders and prices can't change between paying and ordering.
    /// </summary>
    public class StorefrontPayment
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Random id used in the website's address and as the Razorpay receipt.</summary>
        [Required, MaxLength(40)]
        public string Reference { get; set; } = string.Empty;

        [Required, MaxLength(450)]
        public string BuyerUserId { get; set; } = string.Empty;

        public int StoreId { get; set; }

        public int BranchId { get; set; }

        /// <summary>The account the payment was started with (PaymentGatewayAccounts.Id), also after the shop changes accounts.</summary>
        public int GatewayAccountId { get; set; }

        [Required, MaxLength(60)]
        public string RazorpayOrderId { get; set; } = string.Empty;

        [MaxLength(60)]
        public string? RazorpayPaymentId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        /// <summary><see cref="StorefrontPaymentStatus"/>.</summary>
        [Required, MaxLength(20)]
        public string Status { get; set; } = StorefrontPaymentStatus.Created;

        /// <summary>The order to create once paid (BuyerOrder with its items, as JSON).</summary>
        [Required]
        public string OrderJson { get; set; } = string.Empty;

        /// <summary>Set when paid.</summary>
        public int? BuyerOrderId { get; set; }

        /// <summary>When the background check next asks Razorpay about this payment.</summary>
        public DateTime NextCheckAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime? PaidAt { get; set; }
    }

    public static class StorefrontPaymentStatus
    {
        /// <summary>Waiting for the shopper to pay.</summary>
        public const string Created = "Created";
        /// <summary>Money received; the order exists.</summary>
        public const string Paid = "Paid";
        /// <summary>Never paid; no longer checked.</summary>
        public const string Expired = "Expired";
    }
}
