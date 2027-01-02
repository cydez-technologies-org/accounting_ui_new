using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    /// <summary>Place order: the same cart and delivery choice as the quote, plus what the shopper saw and wrote.</summary>
    public class StorefrontPayRequestDto : StorefrontQuoteRequestDto
    {
        /// <summary>"To pay" on the shopper's screen. If the real total differs, nothing is charged and the new quote is returned.</summary>
        public decimal ExpectedTotal { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }
    }

    /// <summary>What the website needs to open Razorpay's payment window.</summary>
    public class StorefrontPayStartDto
    {
        public string Reference { get; set; } = string.Empty;
        /// <summary>True when this same order was just paid already: go to the order, don't pay again.</summary>
        public bool AlreadyPaid { get; set; }
        /// <summary>The shop's public Razorpay key.</summary>
        public string KeyId { get; set; } = string.Empty;
        public string RazorpayOrderId { get; set; } = string.Empty;
        public long AmountPaise { get; set; }
        public string Currency { get; set; } = "INR";
        public string ShopName { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
    }

    public class StorefrontPayStatusDto
    {
        public string Reference { get; set; } = string.Empty;
        /// <summary>Created (not confirmed yet), Paid or Expired.</summary>
        public string Status { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string? RazorpayPaymentId { get; set; }
        /// <summary>The order, once paid.</summary>
        public BuyerOrderResponseDto? Order { get; set; }
    }
}
