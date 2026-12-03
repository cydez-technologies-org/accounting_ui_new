using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.BOM
{
    public class BOMDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<BOMFinalProductDto> FinalProducts { get; set; } = new();
        public List<BOMRawMaterialDto> RawMaterials { get; set; } = new();
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class BOMFinalProductDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal TotalAmount => Qty * PurchaseRate;
    }

    public class BOMRawMaterialDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal TotalAmount => Qty * PurchaseRate;
    }
}
