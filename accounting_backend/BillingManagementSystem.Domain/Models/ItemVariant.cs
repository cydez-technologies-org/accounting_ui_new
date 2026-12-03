using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Represents a variant of an item (e.g., 250g, 1kg for rice or Small, Medium, Large for shirts)
    /// </summary>
    public class ItemVariant
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Parent item this variant belongs to
        /// </summary>
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        /// <summary>
        /// Variant name (e.g., "250g", "1kg", "Small", "Medium")
        /// </summary>
        [Required]
        [MaxLength(100)]
        public required string Name { get; set; }

        /// <summary>
        /// Multiplier for price calculation (e.g., 0.25 for 250g, 1 for 1kg, 5 for 5kg)
        /// For Feature variants, this is typically 1
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Override price (if null, calculated as BasePrice × Multiplier)
        /// Use this for custom pricing on specific variants
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? Price { get; set; }

        /// <summary>
        /// Maximum Retail Price for this variant (Feature variants)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? MRP { get; set; }

        /// <summary>
        /// Sales rate for this variant (Feature variants)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? SaleRate { get; set; }

        /// <summary>
        /// Purchase rate for this variant (Feature variants)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? PurchaseRate { get; set; }

        /// <summary>
        /// Tax percentage for this variant (if different from parent)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? Tax { get; set; }

        /// <summary>
        /// Stock for this variant (only used for Feature variants)
        /// For Qty variants, stock is maintained at the parent Item level
        /// </summary>
        [Column(TypeName = "decimal(18,3)")]
        public decimal Stock { get; set; }

        /// <summary>
        /// Barcode specific to this variant
        /// </summary>
        [MaxLength(100)]
        public string? Barcode { get; set; }

        /// <summary>
        /// Serial numbers stored as JSON for this variant (Feature variants only).
        /// Populated when purchases with serial tracking are recorded against this variant.
        /// </summary>
        public string? SerialNumbersJson { get; set; }

        /// <summary>
        /// Sort order for display
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// Whether this variant is active/available for sale
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Multi-tenant: Store ID
        /// </summary>
        public int? StoreId { get; set; }

        /// <summary>
        /// Multi-tenant: Branch ID
        /// </summary>
        public int? BranchId { get; set; }

        /// <summary>
        /// Rental rate for this variant
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? RentalRate { get; set; }

        /// <summary>
        /// Laundry rate for this variant
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? LaundryRate { get; set; }

        /// <summary>
        /// Calculated price: Override price if set, otherwise BasePrice × Multiplier
        /// </summary>
        [NotMapped]
        public decimal CalculatedPrice => Price ?? (Item?.SalesRate ?? 0) * Multiplier;
    }
}
