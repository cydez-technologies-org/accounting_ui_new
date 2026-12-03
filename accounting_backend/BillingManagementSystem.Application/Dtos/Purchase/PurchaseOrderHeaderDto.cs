using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseOrderHeaderDto
    {
        public int PurchaseOrderId { get; set; }
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public int VendorId { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public string? TaxType { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public string? PaymentType { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedDate { get; set; }
        public int? ConvertedToPurchaseId { get; set; }
        public bool IsConverted => ConvertedToPurchaseId.HasValue;
        public List<PurchaseOrderItemDto> PurchaseOrderItems { get; set; } = new();
    }
}
