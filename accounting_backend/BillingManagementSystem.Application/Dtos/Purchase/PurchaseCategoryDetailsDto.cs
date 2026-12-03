using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseCategoryDetailsRequestDto
    {
        public int? BranchId { get; set; }
        public int? CategoryId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? PurchaseType { get; set; }
    }

    public class PurchaseCategoryDetailsDto
    {
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class PurchaseCategoryDetailsResponseDto
    {
        public List<PurchaseCategoryDetailsDto> Items { get; set; } = new();
        public PurchaseCategoryDetailsSummaryDto Summary { get; set; } = new();
    }

    public class PurchaseCategoryDetailsSummaryDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public int TotalRecords { get; set; }
    }
}
