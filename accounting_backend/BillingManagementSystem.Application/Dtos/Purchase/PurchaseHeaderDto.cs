using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseHeaderDto
    {
        public int PurchaseId { get; set; }
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public int VendorId { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string? BatchNo { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public string TaxType { get; set; } = string.Empty; // GST / IGST / VAT / NonTax
        public decimal DiscountAmount { get; set; }
        public decimal InvoiceDiscountPercentage { get; set; }
        public decimal InvoiceDiscountAmount { get; set; }
        public decimal AdditionCharges { get; set; } // OtherCharges + FreightCharges
        public decimal GrandTotal { get; set; }
        public decimal ReturnedQuantityTotal { get; set; } = 0m; // Total quantity returned
        public decimal ReturnSubTotal { get; set; } = 0m; // Total subtotal of returned items
        public decimal ReturnTaxAmount { get; set; } = 0m; // Total tax amount of returned items
        public decimal ReturnGrandTotal { get; set; } = 0m; // Total grand total of returned items
        public decimal FinalSubTotal { get; set; } // Net subtotal after returns (SubTotal - ReturnSubTotal)
        public decimal FinalTaxAmount { get; set; } // Net tax amount after returns (TaxAmount - ReturnTaxAmount)
        public decimal FinalGrandTotal { get; set; } // Net grand total after returns (GrandTotal - ReturnGrandTotal)
        public string PaymentType { get; set; } = string.Empty;
        public string PurchaseType { get; set; } = "purchase";
        public decimal OtherCharges { get; set; }
        public decimal FreightCharges { get; set; }
        public string? Remarks { get; set; }
        public string? PurchaseNumber { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? CreatedByUserName { get; set; }
        public string? CreatedByUserEmail { get; set; }
        public string? UpdatedByUserId { get; set; }
        public string? UpdatedByUserName { get; set; }
        public string? UpdatedByUserEmail { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<PurchaseItemDto> PurchaseItems { get; set; } = new();
    }
}
