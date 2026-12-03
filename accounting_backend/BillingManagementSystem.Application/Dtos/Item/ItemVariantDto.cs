using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Item
{
    /// <summary>
    /// DTO for displaying item variant information
    /// </summary>
    public class ItemVariantDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Multiplier { get; set; } = 1;
        public decimal? Price { get; set; }
        public decimal CalculatedPrice { get; set; }

        // Feature Variant Pricing
        public decimal? MRP { get; set; }
        public decimal? SaleRate { get; set; }
        public decimal? PurchaseRate { get; set; }
        public decimal? Tax { get; set; }

        public decimal Stock { get; set; }
        public string? Barcode { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public bool SerialNumberAvailable { get; set; } = false;
        public List<string>? SerialNumbers { get; set; }
        public decimal? RentalRate { get; set; }
        public decimal? LaundryRate { get; set; }
    }

    /// <summary>
    /// DTO for creating a new item variant
    /// </summary>
    public class CreateItemVariantDto
    {
        [Required]
        public int ItemId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Multiplier for price calculation (e.g., 0.25 for 250g, 1 for 1kg)
        /// </summary>
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Override price (if null, calculated as BasePrice × Multiplier)
        /// </summary>
        public decimal? Price { get; set; }

        // Feature Variant Pricing
        public decimal? MRP { get; set; }
        public decimal? SaleRate { get; set; }
        public decimal? PurchaseRate { get; set; }
        public decimal? Tax { get; set; }

        /// <summary>
        /// Stock for Feature variants (ignored for Qty variants)
        /// </summary>
        public decimal Stock { get; set; }

        [MaxLength(100)]
        public string? Barcode { get; set; }

        public int SortOrder { get; set; }
    }

    /// <summary>
    /// DTO for updating an existing item variant
    /// </summary>
    public class UpdateItemVariantDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public decimal Multiplier { get; set; } = 1;

        public decimal? Price { get; set; }

        // Feature Variant Pricing
        public decimal? MRP { get; set; }
        public decimal? SaleRate { get; set; }
        public decimal? PurchaseRate { get; set; }
        public decimal? Tax { get; set; }

        public decimal Stock { get; set; }

        [MaxLength(100)]
        public string? Barcode { get; set; }

        public int SortOrder { get; set; }

        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// DTO for creating item with variants in a single request
    /// </summary>
    public class CreateItemWithVariantsDto
    {
        [Required]
        [MaxLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [Required]
        public int CategoryId { get; set; }

        [Required]
        public List<int> BranchIds { get; set; } = new();

        /// <summary>
        /// Variant type: "None", "Qty", or "Feature"
        /// </summary>
        [Required]
        public string VariantType { get; set; } = "None";

        /// <summary>
        /// Base unit (e.g., "kg", "Pack", "Piece")
        /// </summary>
        [MaxLength(50)]
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Base price for the item (variants calculate from this)
        /// </summary>
        public decimal SalesRate { get; set; }

        public decimal PurchaseRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Tax { get; set; }
        public string? HSNCode { get; set; }
        public int? ManufacturerId { get; set; }
        public bool SalesInclusive { get; set; }
        public bool PurchaseInclusive { get; set; }
        public string? Unit { get; set; }

        /// <summary>
        /// Opening stock (only for simple items or Qty variant items)
        /// </summary>
        public decimal Stock { get; set; }

        /// <summary>
        /// List of variants to create with the item
        /// </summary>
        public List<VariantInputDto>? Variants { get; set; }
    }

    /// <summary>
    /// Simplified variant input for batch creation
    /// </summary>
    public class VariantInputDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Override price (optional)
        /// </summary>
        public decimal? Price { get; set; }

        // Feature Variant Pricing
        public decimal? MRP { get; set; }
        public decimal? SaleRate { get; set; }
        public decimal? PurchaseRate { get; set; }
        public decimal? Tax { get; set; }

        /// <summary>
        /// Stock for Feature variants
        /// </summary>
        public decimal Stock { get; set; }

        [MaxLength(100)]
        public string? Barcode { get; set; }

        public int SortOrder { get; set; }

        /// <summary>
        /// Rental rate for this variant (used when item AlsoRental is true)
        /// </summary>
        public decimal? RentalRate { get; set; }

        /// <summary>
        /// Laundry rate for this variant (used when item AlsoLaundry is true)
        /// </summary>
        public decimal? LaundryRate { get; set; }
    }
}
