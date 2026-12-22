using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    // ═══════════════════════════════════════
    //  RESPONSE DTOs
    // ═══════════════════════════════════════

    public class OnlineCatalogItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? OnlineName { get; set; }
        public string? ShortDescription { get; set; }
        public string? Description { get; set; }
        public decimal? OnlinePrice { get; set; }
        public decimal? OnlineMrp { get; set; }
        public string? UnitLabel { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsAvailable { get; set; }
        /// <summary>
        /// Current inventory stock for this item (raw value, can be negative).
        /// For Feature-variant items this is the sum of all variant stocks.
        /// </summary>
        public decimal CurrentStock { get; set; }
        /// <summary>Explicit online available quantity set by admin (null = use inventory stock).</summary>
        public decimal? OnlineAvailableQty { get; set; }
        public List<OnlineCatalogItemImageDto> Images { get; set; } = new();
        public List<OnlineCatalogItemHighlightDto> Highlights { get; set; } = new();
        public List<OnlineCatalogItemVariantDto> Variants { get; set; } = new();
    }

    public class OnlineCatalogItemImageDto
    {
        public int Id { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
    }

    public class OnlineCatalogItemHighlightDto
    {
        public int Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
    }

    public class OnlineCatalogItemVariantDto
    {
        public int Id { get; set; }
        public int ItemVariantId { get; set; }
        public string VariantName { get; set; } = string.Empty;
        public decimal? OnlinePrice { get; set; }
        public decimal? OnlineMrp { get; set; }
        public string? UnitLabel { get; set; }
        public bool IsAvailable { get; set; }
        public int DisplayOrder { get; set; }
        /// <summary>Current inventory stock for this variant (raw, can be negative).</summary>
        public decimal CurrentStock { get; set; }
    }

    // ═══════════════════════════════════════
    //  ADMIN CREATE/UPDATE DTOs
    // ═══════════════════════════════════════

    public class CreateOnlineCatalogItemDto
    {
        [Required]
        public int ItemId { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [MaxLength(200)]
        public string? OnlineName { get; set; }

        [MaxLength(500)]
        public string? ShortDescription { get; set; }

        public string? Description { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlinePrice { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlineMrp { get; set; }

        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        public int DisplayOrder { get; set; } = 0;

        public bool IsAvailable { get; set; } = true;

        /// <summary>Explicit online available quantity (null = use inventory stock).</summary>
        [Range(0, double.MaxValue)]
        public decimal? OnlineAvailableQty { get; set; }

        public List<CreateOnlineCatalogItemImageDto>? Images { get; set; }
        public List<CreateOnlineCatalogItemHighlightDto>? Highlights { get; set; }
        public List<CreateOnlineCatalogItemVariantDto>? Variants { get; set; }
    }

    public class UpdateOnlineCatalogItemDto
    {
        [MaxLength(200)]
        public string? OnlineName { get; set; }

        [MaxLength(500)]
        public string? ShortDescription { get; set; }

        public string? Description { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlinePrice { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlineMrp { get; set; }

        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        public int? CategoryId { get; set; }

        public int? DisplayOrder { get; set; }

        public bool? IsAvailable { get; set; }

        /// <summary>Explicit online available quantity (null = use inventory stock).</summary>
        [Range(0, double.MaxValue)]
        public decimal? OnlineAvailableQty { get; set; }
    }

    public class CreateOnlineCatalogItemImageDto
    {
        [Required]
        public string ImageUrl { get; set; } = string.Empty;

        public int DisplayOrder { get; set; } = 0;
    }

    public class CreateOnlineCatalogItemHighlightDto
    {
        [Required]
        [MaxLength(100)]
        public string Key { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string Value { get; set; } = string.Empty;

        public int DisplayOrder { get; set; } = 0;
    }

    public class CreateOnlineCatalogItemVariantDto
    {
        [Required]
        public int ItemVariantId { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlinePrice { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? OnlineMrp { get; set; }

        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        public bool IsAvailable { get; set; } = true;

        public int DisplayOrder { get; set; } = 0;
    }

    // ═══════════════════════════════════════
    //  PUBLIC BUYER DTOs (lightweight)
    // ═══════════════════════════════════════

    public class PublicCatalogItemListDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ShortDescription { get; set; }
        public decimal Price { get; set; }
        public decimal? Mrp { get; set; }
        public string? UnitLabel { get; set; }
        public string? ImageUrl { get; set; }
        public bool HasVariants { get; set; }
        public int? DiscountPercent { get; set; }
        public decimal Stock { get; set; }
        /// <summary>GST % for the item (the variant's own rate when it has one).</summary>
        public decimal TaxPercent { get; set; }
        /// <summary>True when Price already includes GST (the item's "sales rate inclusive" setting).</summary>
        public bool TaxInclusive { get; set; }
    }

    public class PublicCatalogItemDetailDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ShortDescription { get; set; }
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public decimal? Mrp { get; set; }
        public string? UnitLabel { get; set; }
        public int? DiscountPercent { get; set; }
        public decimal Stock { get; set; }
        /// <summary>GST % for the item (the variant's own rate when it has one).</summary>
        public decimal TaxPercent { get; set; }
        /// <summary>True when Price already includes GST (the item's "sales rate inclusive" setting).</summary>
        public bool TaxInclusive { get; set; }
        public List<OnlineCatalogItemImageDto> Images { get; set; } = new();
        public List<OnlineCatalogItemHighlightDto> Highlights { get; set; } = new();
        public List<PublicCatalogVariantDto> Variants { get; set; } = new();
    }

    public class PublicCatalogVariantDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal? Mrp { get; set; }
        public string? UnitLabel { get; set; }
        public int? DiscountPercent { get; set; }
        public bool IsAvailable { get; set; }
        public decimal Stock { get; set; }
        /// <summary>GST % for the item (the variant's own rate when it has one).</summary>
        public decimal TaxPercent { get; set; }
        /// <summary>True when Price already includes GST (the item's "sales rate inclusive" setting).</summary>
        public bool TaxInclusive { get; set; }
    }

    public class PublicCategoryDto
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int ItemCount { get; set; }
    }
}
