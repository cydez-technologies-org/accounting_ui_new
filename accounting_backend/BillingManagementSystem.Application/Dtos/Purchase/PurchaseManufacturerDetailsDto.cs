using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseManufacturerDetailsRequestDto
    {
        public int? BranchId { get; set; }
        public int? ManufacturerId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? PurchaseType { get; set; }
    }

    public class PurchaseManufacturerDetailsDto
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

    public class PurchaseManufacturerDetailsResponseDto
    {
        public List<PurchaseManufacturerDetailsDto> Items { get; set; } = new();
        public PurchaseManufacturerDetailsSummaryDto Summary { get; set; } = new();
    }

    public class PurchaseManufacturerDetailsSummaryDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public int TotalRecords { get; set; }
    }
}
