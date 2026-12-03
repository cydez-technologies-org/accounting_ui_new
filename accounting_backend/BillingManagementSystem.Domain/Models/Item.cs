using BillingManagementSystem.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Item
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public required string ItemCode { get; set; }

        [MaxLength(100)]
        public string? Barcode { get; set; }

        [Required]
        [MaxLength(200)]
        public required string ItemName { get; set; }

        // Foreign key to Category
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        //Item classification
        [Required]
        public ItemClass ItemClass { get; set; } = ItemClass.General;

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Type of variant: None (simple item), Qty (shared stock), Feature (separate stock)
        /// </summary>
        public VariantType VariantType { get; set; } = VariantType.None;

        /// <summary>
        /// Base unit for variant calculation (e.g., "kg", "Pack", "Full", "Piece")
        /// </summary>
        [MaxLength(50)]
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Whether this item has variants
        /// </summary>
        public bool HasVariants { get; set; } = false;

        /// <summary>
        /// Navigation property for variants
        /// </summary>
        public ICollection<ItemVariant>? Variants { get; set; }


        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SalesRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MRP { get; set; }

        public decimal Stock { get; set; }

        public decimal Tax { get; set; }

        [Required]
        [MaxLength(20)]
        public string GSTType { get; set; } = null!;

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
        /// Item name in regional language
        /// </summary>
        [MaxLength(200)]
        public string? RegionalName { get; set; }

        /// <summary>
        /// Foreign key to Manufacturer
        /// </summary>
        public int? ManufacturerId { get; set; }
        public Manufacturer? Manufacturer { get; set; }

        /// <summary>
        /// Whether Sales Rate includes GST
        /// </summary>
        public bool SalesInclusive { get; set; } = false;

        /// <summary>
        /// Whether Purchase Rate includes GST
        /// </summary>
        public bool PurchaseInclusive { get; set; } = false;

        /// <summary>
        /// Primary unit (e.g., Pcs, Kg, Ltr)
        /// </summary>
        [MaxLength(20)]
        public string? Unit { get; set; }

        /// <summary>
        /// Net weight/volume of the product (e.g., 250 for 250ml oil)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? NetWeight { get; set; }

        /// <summary>
        /// Storage rack location
        /// </summary>
        [MaxLength(50)]
        public string? Rack { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        /// <summary>
        /// Whether the item is active or inactive
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// True when this item requires serial-number tracking.
        /// </summary>
        public bool SerialNumberAvailable { get; set; } = false;

        /// <summary>
        /// Optional JSON array of serial numbers stored for this item.
        /// </summary>
        public string? SerialNumbersJson { get; set; }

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
        [Column(TypeName = "decimal(18,2)")]
        public decimal? RentalRate { get; set; }

        // ============================================
        // LAUNDRY SUPPORT
        // ============================================

        /// <summary>
        /// Whether this item is also available for laundry
        /// </summary>
        public bool AlsoLaundry { get; set; } = false;

        /// <summary>
        /// Laundry rate for non-variant items (used when VariantType is None)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? LaundryRate { get; set; }

        public string? Remarks { get; set; }

        public ICollection<AdditionalBarcode>? AdditionalBarcodes { get; set; }

        /// <summary>
        /// ImportHistory record that created this item (null for manually created items).
        /// Used to undo/delete an import.
        /// </summary>
        public int? ImportHistoryId { get; set; }

        // Multi-tenant fields
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
    }
}
