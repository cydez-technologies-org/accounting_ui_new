using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class ReceiptSettings
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [MaxLength(50)]
        public string TemplateId { get; set; } = "standard_80mm";

        [MaxLength(10)]
        public string PaperSize { get; set; } = "80mm";

        // General settings
        public bool ShowLogo { get; set; } = true;
        public bool ShowQrCode { get; set; } = false;
        public bool ShowBarcode { get; set; } = true;
        public bool ShowMrp { get; set; } = true;
        public bool ShowSavings { get; set; } = true;
        public bool ShowTaxBreakdown { get; set; } = true;
        public bool ShowAmountInWords { get; set; } = false;
        public bool ShowCashReceived { get; set; } = false;
        public bool ShowBalanceGiven { get; set; } = false;

        // Item column settings
        public bool ShowItemHsn { get; set; } = false;
        public bool ShowItemMrp { get; set; } = true;
        public bool ShowItemRate { get; set; } = true;

        // Header settings
        public bool ShowStoreName { get; set; } = true;
        public bool ShowStoreAddress { get; set; } = true;
        public bool ShowStorePhone { get; set; } = true;
        public bool ShowGstNumber { get; set; } = true;
        public bool ShowCustomerName { get; set; } = true;

        // Footer settings
        public bool ShowThankYouMessage { get; set; } = true;
        [MaxLength(200)]
        public string ThankYouMessage { get; set; } = "Thank you for shopping!";
        public bool ShowReturnPolicy { get; set; } = false;
        [MaxLength(500)]
        public string? ReturnPolicyText { get; set; }
        public bool ShowOutstandingAmount { get; set; } = true;

        // Custom branding
        [MaxLength(500)]
        public string? LogoUrl { get; set; }
        [MaxLength(500)]
        public string? CustomHeaderText { get; set; }
        [MaxLength(500)]
        public string? CustomFooterText { get; set; }

        // Print setup / font settings
        [MaxLength(50)]
        public string FontFamily { get; set; } = "Monospace";
        public int FontSize { get; set; } = 12;
        public double LetterSpacing { get; set; } = 0.0;
        public bool ReceiptPrintTaxDetails { get; set; } = false;
        [MaxLength(100)]
        public string ReceiptTitle { get; set; } = "Invoice";
        public bool RetailBillShowLogo { get; set; } = false;
        public bool KotGenerateBillShowLogo { get; set; } = false;
        public bool KotSettleBillShowLogo { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
