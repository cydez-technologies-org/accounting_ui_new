using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCatalogItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        [Required]
        public int ItemId { get; set; }

        [Required]
        public int CategoryId { get; set; }

        /// <summary>
        /// Display name override (null = use Item.ItemName)
        /// </summary>
        [MaxLength(200)]
        public string? OnlineName { get; set; }

        /// <summary>
        /// Short one-liner description
        /// </summary>
        [MaxLength(500)]
        public string? ShortDescription { get; set; }

        /// <summary>
        /// Full product description (long text)
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Online selling price (null = use Item.SalesRate)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OnlinePrice { get; set; }

        /// <summary>
        /// MRP for showing discount strikethrough (null = use Item.MRP)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OnlineMrp { get; set; }

        /// <summary>
        /// Per-unit pricing label (e.g., "₹4/100 g")
        /// </summary>
        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        /// <summary>
        /// Display order within category
        /// </summary>
        public int DisplayOrder { get; set; } = 0;

        /// <summary>
        /// Whether this item is available for online ordering
        /// </summary>
        public bool IsAvailable { get; set; } = true;

        /// <summary>
        /// Explicit online available quantity. When set, buyers see this value instead of Item.Stock.
        /// Auto-incremented by purchase entries; auto-decremented by convert-to-POS.
        /// Null = fall back to Item.Stock.
        /// </summary>
        [Column(TypeName = "decimal(18,3)")]
        public decimal? OnlineAvailableQty { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }

        [ForeignKey("ItemId")]
        public virtual Item? Item { get; set; }

        [ForeignKey("CategoryId")]
        public virtual Category? Category { get; set; }

        public virtual ICollection<OnlineCatalogItemImage>? Images { get; set; }
        public virtual ICollection<OnlineCatalogItemHighlight>? Highlights { get; set; }
        public virtual ICollection<OnlineCatalogItemVariant>? Variants { get; set; }
    }
}
