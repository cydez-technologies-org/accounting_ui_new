using System;
using System.Collections.Generic;
using System.Linq;

namespace BillingManagementSystem.Application.Dtos.ProductionEntry
{
    public class ProductionEntryDto
    {
        public int Id { get; set; }
        public string PENumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? Reference { get; set; }
        public int? BOMId { get; set; }
        public string? BOMName { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<ProductionFinalProductItemDto> FinalProductItems { get; set; } = new();
        public List<ProductionRawMaterialItemDto> RawMaterialItems { get; set; } = new();
        public decimal FinalProductsTotal => FinalProductItems.Sum(x => x.TotalAmount);
        public decimal RawMaterialsTotal => RawMaterialItems.Sum(x => x.TotalAmount);
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class ProductionFinalProductItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal TotalAmount => Qty * PurchaseRate;
        public decimal CurrentStock { get; set; }
        public decimal Multiplier { get; set; }
    }

    public class ProductionRawMaterialItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal TotalAmount => Qty * PurchaseRate;
        public decimal CurrentStock { get; set; }
        public decimal Multiplier { get; set; }
    }
}
