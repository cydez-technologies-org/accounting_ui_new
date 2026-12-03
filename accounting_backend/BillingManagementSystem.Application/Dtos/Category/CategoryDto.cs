using BillingManagementSystem.Application.Dtos.Item;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.Category
{
    public class CategoryDto
    {
        public int Id { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public List<CategoryItemDto> Items { get; set; } = new();
    }

    public class CategoryItemDto
    {
        public int Id { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string ItemName { get; set; } = string.Empty;

        /// <summary>
        /// Category info — populated in global search results
        /// </summary>
        public int? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public string? RegionalName { get; set; }
        public ItemClass ItemClass { get; set; }
        public decimal Stock { get; set; }
        public decimal SalesRate { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Tax { get; set; }
        public string? ImageUrl { get; set; }
        public int? BranchId { get; set; }
        public string GstType { get; set; } = string.Empty;
        public decimal GstInPurchaseRate { get; set; }
        public decimal GstInSalesRate { get; set; }
        public bool SalesInclusive { get; set; }
        public bool PurchaseInclusive { get; set; }
        public decimal CostValue { get; set; }
        public decimal SaleValue { get; set; }
        public bool SwitchToRegionalLanguage { get; set; }
        public bool NegativeStockEntry { get; set; }
        public bool IsActive { get; set; } = true;
        public bool SerialNumberAvailable { get; set; }
        public List<string>? SerialNumbers { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant type: None, Qty, or Feature
        /// </summary>
        public VariantType VariantType { get; set; } = VariantType.None;

        /// <summary>
        /// Base unit for variants (e.g., "kg", "Pack", "Full")
        /// </summary>
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Primary selling unit (e.g., Pcs, Kg, Ltr)
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// Whether this item has variants
        /// </summary>
        public bool HasVariants { get; set; }

        /// <summary>
        /// List of variants for POS display
        /// </summary>
        public List<CategoryItemVariantDto>? Variants { get; set; }

        // Rental fields
        public bool AlsoRental { get; set; }
        public decimal? RentalRate { get; set; }
        public decimal? GstInRentalRate { get; set; }

        // Laundry fields
        public bool AlsoLaundry { get; set; }
        public decimal? LaundryRate { get; set; }
        public decimal? GstInLaundryRate { get; set; }
    }

    /// <summary>
    /// Simplified variant DTO for category item display
    /// </summary>
    public class CategoryItemVariantDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Multiplier { get; set; } = 1;
        public decimal Price { get; set; }
        
        // Feature Variant Pricing
        public decimal? MRP { get; set; }
        public decimal? SaleRate { get; set; }
        public decimal? PurchaseRate { get; set; }
        public decimal? Tax { get; set; }
        public decimal GstInPurchaseRate { get; set; }
        public decimal GstInSalesRate { get; set; }
        
        public decimal Stock { get; set; }
        public string? Barcode { get; set; }
        public bool SerialNumberAvailable { get; set; } = false;
        public List<string>? SerialNumbers { get; set; }
        public decimal? RentalRate { get; set; }
        public decimal? GstInRentalRate { get; set; }
        public decimal? LaundryRate { get; set; }
        public decimal? GstInLaundryRate { get; set; }
    }
}
