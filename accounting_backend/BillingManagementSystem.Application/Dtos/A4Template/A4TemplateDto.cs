using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.A4Template
{
    public class A4TemplateDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public int BranchId { get; set; }
        public string TemplateName { get; set; } = default!;
        public bool IsDefault { get; set; }
        public string? Logo1Url { get; set; }
        public string? Logo2Url { get; set; }
        public string? TermsAndConditions { get; set; }
        public string? SealImageUrl { get; set; }
        public string? BankAccountName { get; set; }
        public string? AccountNo { get; set; }
        public string? Bank { get; set; }
        public string? BankBranch { get; set; }
        public string? IFSC { get; set; }
        public string? QRCodeImageUrl { get; set; }
        public string? UpiId { get; set; }
        public string? WtsFileName { get; set; }
        public string? VisibleColumns { get; set; }
        public string? HeaderSettings { get; set; }
        public string? FooterSettings { get; set; }
        public bool ShowOldBalanceAmount { get; set; } = true;
        public bool ShowCurrentBillAmount { get; set; } = true;
        public bool ShowTotalAmount { get; set; } = true;
        public bool ShowPaidAmount { get; set; } = true;
        public bool ShowBalanceAmount { get; set; } = true;
        public bool ShowTransportDetails { get; set; } = true;
    }

    public class CreateA4TemplateDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public string TemplateName { get; set; } = default!;
        public IFormFile? Logo1 { get; set; }
        public IFormFile? Logo2 { get; set; }
        public string? TermsAndConditions { get; set; }
        public IFormFile? Seal { get; set; }
        public string? BankAccountName { get; set; }
        public string? AccountNo { get; set; }
        public string? Bank { get; set; }
        public string? BankBranch { get; set; }
        public string? IFSC { get; set; }
        public IFormFile? QRCode { get; set; }
        public string? UpiId { get; set; }
        public bool ShowOldBalanceAmount { get; set; } = true;
        public bool ShowCurrentBillAmount { get; set; } = true;
        public bool ShowTotalAmount { get; set; } = true;
        public bool ShowPaidAmount { get; set; } = true;
        public bool ShowBalanceAmount { get; set; } = true;
        public bool ShowTransportDetails { get; set; } = true;
    }

    public class UpdateA4TemplateDto
    {
        [Required]
        public string TemplateName { get; set; } = default!;
        public IFormFile? Logo1 { get; set; }
        public IFormFile? Logo2 { get; set; }
        public string? TermsAndConditions { get; set; }
        public IFormFile? Seal { get; set; }
        public string? BankAccountName { get; set; }
        public string? AccountNo { get; set; }
        public string? Bank { get; set; }
        public string? BankBranch { get; set; }
        public string? IFSC { get; set; }
        public IFormFile? QRCode { get; set; }
        public string? UpiId { get; set; }
        public bool ShowOldBalanceAmount { get; set; } = true;
        public bool ShowCurrentBillAmount { get; set; } = true;
        public bool ShowTotalAmount { get; set; } = true;
        public bool ShowPaidAmount { get; set; } = true;
        public bool ShowBalanceAmount { get; set; } = true;
        public bool ShowTransportDetails { get; set; } = true;
    }
}
