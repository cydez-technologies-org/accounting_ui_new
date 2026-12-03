using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.ProductionEntry
{
    public class CreateProductionEntryDto
    {
        public int? BranchId { get; set; }
        public DateTime Date { get; set; }
        public string? Reference { get; set; }
        public int? BOMId { get; set; }
        public List<CreateProductionFinalProductItemDto> FinalProductItems { get; set; } = new();
        public List<CreateProductionRawMaterialItemDto> RawMaterialItems { get; set; } = new();
    }

    public class CreateProductionFinalProductItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }

    public class CreateProductionRawMaterialItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}
