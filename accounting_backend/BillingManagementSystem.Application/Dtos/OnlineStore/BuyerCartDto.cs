using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    public class AddBuyerCartItemDto
    {
        [Required]
        public int OnlineCatalogItemId { get; set; }

        public int? OnlineCatalogItemVariantId { get; set; }

        [Range(1, 1000)]
        public int Quantity { get; set; } = 1;
    }

    public class UpdateBuyerCartItemQuantityDto
    {
        [Range(1, 1000)]
        public int Quantity { get; set; }
    }

    public class BulkUpdateBuyerCartItemQuantityDto
    {
        [Required]
        public int CartItemId { get; set; }

        [Range(1, 1000)]
        public int Quantity { get; set; }
    }

    public class BuyerCartItemDto
    {
        public int CartItemId { get; set; }
        public int CatalogItemId { get; set; }
        public int? CatalogVariantId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string? UnitLabel { get; set; }
        public string? ImageUrl { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal? UnitMrp { get; set; }
        public decimal LineTotal { get; set; }
        public decimal? LineMrpTotal { get; set; }
        public decimal AvailableStock { get; set; }
        public bool IsOutOfStock { get; set; }
        public bool IsQuantityExceeded { get; set; }
        public bool HasVariants { get; set; }
    }

    public class BuyerCartResponseDto
    {
        public int? CartId { get; set; }
        public int BranchId { get; set; }
        public int? StoreId { get; set; }
        public decimal? DeliveryFee { get; set; }
        public decimal? HandlingFee { get; set; }
        public int ItemCount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal TotalMrp { get; set; }
        public decimal TotalSavings { get; set; }
        public bool HasStockIssues { get; set; }
        public List<BuyerCartItemDto> Items { get; set; } = new();
    }
}
