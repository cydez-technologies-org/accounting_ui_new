using BillingManagementSystem.Domain.Enums;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Item
{
    public class ItemDto
    {
        public int Id { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public ItemClass ItemClass { get; set; }
        public string ItemClassName => ItemClass.ToString();

        public decimal PurchaseRate { get; set; }
        public decimal SalesRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Stock { get; set; }
        public decimal Tax { get; set; }
        public string SaleGstType { get; set; } = null!;
        public string PurchaseGstType { get; set; } = null!;
        public string? HSNCode { get; set; }
        public string? SACCode { get; set; }
        public string? RegionalName { get; set; }
        public int? ManufacturerId { get; set; }
        public string? ManufacturerName { get; set; }
        public bool SalesInclusive { get; set; }
        public bool PurchaseInclusive { get; set; }
        public string? Unit { get; set; }
        public decimal? NetWeight { get; set; }
        public string? Rack { get; set; }
        public decimal Cost { get; set; }
        public decimal GstInPurchaseRate { get; set; }
        public decimal GstInSalesRate { get; set; }
        public string? ImageUrl { get; set; }
        
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string? RegionalLanguage { get; set; }
        public bool SwitchToRegionalLanguage { get; set; }
        public bool NegativeStockEntry { get; set; }
        public bool IsActive { get; set; } = true;
        public bool SerialNumberAvailable { get; set; } = false;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? SerialNumbers { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant type: None, Qty, or Feature
        /// </summary>
        public VariantType VariantType { get; set; } = VariantType.None;
        public string VariantTypeName => VariantType.ToString();

        /// <summary>
        /// Base unit for variant calculation
        /// </summary>
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Whether this item has variants
        /// </summary>
        public bool HasVariants { get; set; }

        /// <summary>
        /// List of variants (if any)
        /// </summary>
        public List<ItemVariantDto>? Variants { get; set; }

        // ============================================
        // RENTAL SUPPORT
        // ============================================

        /// <summary>
        /// Whether this item is also available for rental
        /// </summary>
        public bool AlsoRental { get; set; }

        /// <summary>
        /// Rental rate for non-variant items
        /// </summary>
        public decimal? RentalRate { get; set; }

        // ============================================
        // LAUNDRY SUPPORT
        // ============================================

        /// <summary>
        /// Whether this item is also available for laundry
        /// </summary>
        public bool AlsoLaundry { get; set; }

        /// <summary>
        /// Laundry rate for non-variant items
        /// </summary>
        public decimal? LaundryRate { get; set; }

        public string? Remarks { get; set; }

        public List<AdditionalBarcodeDto>? AdditionalBarcodes { get; set; }
    }
}
