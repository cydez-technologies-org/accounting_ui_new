using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.BOM
{
    public class CreateBOMDto
    {
        public string Name { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public List<CreateBOMFinalProductDto> FinalProducts { get; set; } = new();
        public List<CreateBOMRawMaterialDto> RawMaterials { get; set; } = new();
    }

    public class CreateBOMFinalProductDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
    }

    public class CreateBOMRawMaterialDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Qty { get; set; }
        public decimal PurchaseRate { get; set; }
    }
}
