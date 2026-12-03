using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.PurchaseReturn
{
    public class PurchaseReturnDto
    {
        public int PurchaseReturnId { get; set; }
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        
        // Purchase Reference
        public int PurchaseId { get; set; }
        public string PurchaseInvoiceNumber { get; set; } = string.Empty;
        public DateTime PurchaseInvoiceDate { get; set; }
        
        // Return Details
        public string ReturnNumber { get; set; } = string.Empty;
        public DateTime ReturnDate { get; set; }
        
        // Vendor Information
        public int VendorId { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string VendorCode { get; set; } = string.Empty;
        public string? VendorContactPerson { get; set; }
        public string? VendorPhone { get; set; }
        
        // Financial Details
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal NetRefundAmount { get; set; } // Calculated: GrandTotal
        
        // Return Metadata
        public string? Reason { get; set; }
        public string? Remarks { get; set; }

        /// <summary>
        /// Payment type: Cash / Credit
        /// </summary>
        public string PaymentType { get; set; } = "Cash";

        /// <summary>
        /// Tax type: GST / IGST / NonTax
        /// </summary>
        public string TaxType { get; set; } = "GST";

        public int TotalItemsReturned { get; set; } // Count of items in this return
        public decimal TotalQuantityReturned { get; set; } // Sum of quantities in this return
        
        // Audit Trail
        public DateTime CreatedDate { get; set; }
        public string ReturnStatus { get; set; } = "Completed"; // Can be Pending, Completed, Cancelled
        
        // Line Items
        public List<PurchaseReturnItemDto> PurchaseReturnItems { get; set; } = new();
    }
}
