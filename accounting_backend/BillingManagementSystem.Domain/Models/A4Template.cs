using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class A4Template
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        [Required]
        [MaxLength(200)]
        public string TemplateName { get; set; } = "Default";

        public bool IsDefault { get; set; } = false;

        // Logos (0, 1, or 2) — stored as file paths
        [MaxLength(500)]
        public string? Logo1Url { get; set; }

        [MaxLength(500)]
        public string? Logo2Url { get; set; }

        // Terms and Conditions (optional)
        public string? TermsAndConditions { get; set; }

        // Seal image (optional)
        [MaxLength(500)]
        public string? SealImageUrl { get; set; }

        // Bank Account Details
        [MaxLength(200)]
        public string? BankAccountName { get; set; }

        [MaxLength(50)]
        public string? AccountNo { get; set; }

        [MaxLength(200)]
        public string? Bank { get; set; }

        [MaxLength(200)]
        public string? BankBranch { get; set; }

        [MaxLength(20)]
        public string? IFSC { get; set; }

        // QR Code image (optional)
        [MaxLength(500)]
        public string? QRCodeImageUrl { get; set; }

        // UPI ID (optional)
        [MaxLength(100)]
        public string? UpiId { get; set; }

        // WTS Template Import settings (JSON)
        [MaxLength(200)]
        public string? WtsFileName { get; set; }

        /// <summary>JSON array of visible item column keys, e.g. ["No","ProductName","Qty","Rate","Total"]</summary>
        public string? VisibleColumns { get; set; }

        /// <summary>JSON object of header field visibility, e.g. {"VchTime":false,"TaxMode":false}</summary>
        public string? HeaderSettings { get; set; }

        /// <summary>JSON object of footer field visibility, e.g. {"BankDetails":true,"Remarks":true}</summary>
        public string? FooterSettings { get; set; }

        // Bill amount summary line visibility (invoice footer)
        public bool ShowOldBalanceAmount { get; set; } = true;
        public bool ShowCurrentBillAmount { get; set; } = true;
        public bool ShowTotalAmount { get; set; } = true;
        public bool ShowPaidAmount { get; set; } = true;
        public bool ShowBalanceAmount { get; set; } = true;
        public bool ShowTransportDetails { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
