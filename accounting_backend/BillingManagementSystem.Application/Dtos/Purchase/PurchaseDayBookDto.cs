using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseDayBookRequestDto
    {
        public int? VendorId { get; set; }
        public int? BranchId { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public string? PurchaseType { get; set; }
    }

    public class PurchaseDayBookDto
    {
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = "LocalPurchase";
        public string InvoiceNo { get; set; } = string.Empty;
        public string? RefNo { get; set; }
        public string MOP { get; set; } = string.Empty; // Cash / Credit / Bank / UPI
        public string VendorCode { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string? GSTIN { get; set; }
        public string TaxType { get; set; } = string.Empty; // GST / IGST / NonTax
        public string? ContactNo { get; set; }
        public string? Remarks { get; set; }
        public string? EmailId { get; set; }
        public string? Address { get; set; }
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal Exempted { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal CashDiscount { get; set; }
        public decimal CashAmount { get; set; }
        public decimal CardAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BankAmount { get; set; }
        public decimal UpiAmount { get; set; }
        public decimal BillAmount { get; set; }
    }

    public class PurchaseDayBookResponseDto
    {
        public List<PurchaseDayBookDto> Items { get; set; } = new();
        public PurchaseDayBookSummaryDto Summary { get; set; } = new();
    }

    public class PurchaseDayBookSummaryDto
    {
        public decimal TotalGrossAmount { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalExempted { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalRoundOff { get; set; }
        public decimal TotalCashDiscount { get; set; }
        public decimal TotalCashAmount { get; set; }
        public decimal TotalCardAmount { get; set; }
        public decimal TotalCreditAmount { get; set; }
        public decimal TotalBankAmount { get; set; }
        public decimal TotalUpiAmount { get; set; }
        public decimal TotalBillAmount { get; set; }
        public int TotalRecords { get; set; }
    }
}
