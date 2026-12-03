namespace BillingManagementSystem.Application.Dtos.Recipe
{
    // ── Response DTOs ──

    public class RecipeDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = null!;
        public string? ItemCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public int? BranchId { get; set; }
        public decimal BatchSize { get; set; }
        public decimal CostPerItem { get; set; }
        public decimal RawMaterialCost { get; set; }
        public decimal AdditionalChargesTotal { get; set; }
        public List<RecipeAdditionalChargeDto> AdditionalCharges { get; set; } = new();
        public List<RecipeItemDto> RecipeItems { get; set; } = new();
    }

    public class RecipeItemDto
    {
        public int Id { get; set; }
        public int RawItemId { get; set; }
        public string RawItemName { get; set; } = null!;
        public string? RawItemCode { get; set; }
        public decimal Quantity { get; set; }
        public decimal OriginalQuantity { get; set; }
        public string? Unit { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal Cost { get; set; }
        public decimal AvailableStock { get; set; }
    }

    public class RecipeAdditionalChargeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public decimal Amount { get; set; }
    }

    // ── Request DTOs ──

    public class CreateRecipeDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public int? BranchId { get; set; }
        /// <summary>
        /// "batch" = quantities are for the whole batch (divide by batchSize)
        /// "perItem" = quantities are already per 1 item
        /// </summary>
        public string QuantityMode { get; set; } = "perItem";
        public decimal BatchSize { get; set; } = 1;
        public required List<CreateRecipeItemDto> RecipeItems { get; set; }
        public List<CreateRecipeAdditionalChargeDto>? AdditionalCharges { get; set; }
    }

    public class CreateRecipeItemDto
    {
        public int RawItemId { get; set; }
        public decimal Quantity { get; set; }
        public string? Unit { get; set; }
    }

    public class CreateRecipeAdditionalChargeDto
    {
        public required string Name { get; set; }
        public decimal Amount { get; set; }
    }

    public class UpdateRecipeDto
    {
        public string QuantityMode { get; set; } = "perItem";
        public decimal BatchSize { get; set; } = 1;
        public required List<CreateRecipeItemDto> RecipeItems { get; set; }
        public List<CreateRecipeAdditionalChargeDto>? AdditionalCharges { get; set; }
    }

    public class UpdatePurchaseRateDto
    {
        public int ItemId { get; set; }
        public decimal PurchaseRate { get; set; }
        public int? VariantId { get; set; }
    }
}
