using BillingManagementSystem.Domain.Enums;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Item
{
    public class CreateItemDto
    {
        [MaxLength(100)]
        public string? Barcode { get; set; }

        [Required]
        [MaxLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [Required]
        public int CategoryId { get; set; }
        
        [Required]
        public List<int> BranchIds { get; set; } = new(); // Accept list of branch IDs
        
        [Required]
        public ItemClass ItemClass { get; set; } = ItemClass.General;  

        public decimal PurchaseRate { get; set; }
        public decimal SalesRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Stock { get; set; }
        public decimal Tax { get; set; }

        /// <summary>
        /// HSN/SAC Code for GST
        /// </summary>
        [MaxLength(20)]
        public string? HSNCode { get; set; }

        /// <summary>
        /// SAC Code for GST (Services)
        /// </summary>
        [MaxLength(20)]
        public string? SACCode { get; set; }

        /// <summary>
        /// Item names in regional languages (matching branchIds order)
        /// </summary>
        public List<string>? RegionalNames { get; set; }

        /// <summary>
        /// Foreign key to Manufacturer (dropdown selection)
        /// </summary>
        public int? ManufacturerId { get; set; }

        /// <summary>
        /// Whether Sales Rate includes GST (true = inclusive, false = exclusive)
        /// </summary>
        public bool SalesInclusive { get; set; } = false;

        /// <summary>
        /// Whether Purchase Rate includes GST (true = inclusive, false = exclusive)
        /// </summary>
        public bool PurchaseInclusive { get; set; } = false;

        /// <summary>
        /// Primary unit (e.g., Pcs, Kg, Ltr, Box)
        /// </summary>
        [MaxLength(20)]
        public string? Unit { get; set; }

        /// <summary>
        /// Net weight/volume of the product (e.g., 250 for 250ml oil)
        /// </summary>
        public decimal? NetWeight { get; set; }

        /// <summary>
        /// Storage rack location (e.g., A-12-3)
        /// </summary>
        [MaxLength(50)]
        public string? Rack { get; set; }

        public IFormFile? Image { get; set; }

        /// <summary>
        /// Whether the item is active or inactive (defaults to true)
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// True when this item requires serial number tracking.
        /// </summary>
        public bool SerialNumberAvailable { get; set; } = false;

        /// <summary>
        /// Optional serial numbers list.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant type: "None", "Qty", or "Feature"
        /// </summary>
        public VariantType VariantType { get; set; } = VariantType.None;

        /// <summary>
        /// Base unit for variants (e.g., "kg", "Pack", "Full")
        /// </summary>
        [MaxLength(50)]
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Whether this item has variants
        /// </summary>
        public bool HasVariants { get; set; } = false;

        /// <summary>
        /// List of variants to create with the item
        /// </summary>
        public List<VariantInputDto>? Variants { get; set; }

        // ============================================
        // RENTAL SUPPORT
        // ============================================

        /// <summary>
        /// Whether this item is also available for rental
        /// </summary>
        public bool AlsoRental { get; set; } = false;

        /// <summary>
        /// Rental rate for non-variant items (used when VariantType is None)
        /// </summary>
        public decimal? RentalRate { get; set; }

        // ============================================
        // LAUNDRY SUPPORT
        // ============================================

        /// <summary>
        /// Whether this item is also available for laundry
        /// </summary>
        public bool AlsoLaundry { get; set; } = false;

        /// <summary>
        /// Laundry rate for non-variant items
        /// </summary>
        public decimal? LaundryRate { get; set; }

        public string? Remarks { get; set; }
    }
}
