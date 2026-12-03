using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseItemDetailsRequestDto
    {
        public int? BranchId { get; set; }
        public int? ItemId { get; set; }
        public int? VendorId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? PurchaseType { get; set; }
    }

    public class PurchaseItemDetailsDto
    {
        public DateTime InvDate { get; set; }
        public string InvNo { get; set; } = string.Empty;
        public string VendorCode { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class PurchaseItemDetailsResponseDto
    {
        public List<PurchaseItemDetailsDto> Items { get; set; } = new();
        public PurchaseItemDetailsSummaryDto Summary { get; set; } = new();
    }

    public class PurchaseItemDetailsSummaryDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public int TotalRecords { get; set; }
    }
}
