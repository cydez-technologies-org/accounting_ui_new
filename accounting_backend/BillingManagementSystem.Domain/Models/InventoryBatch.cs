using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Tracks inventory batches for FIFO costing.
    /// Each purchase creates a batch with quantity and cost.
    /// Sales deduct from oldest batch first.
    /// </summary>
    public class InventoryBatch
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }

        /// <summary>
        /// Variant ID if this batch is for a specific variant
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }

        /// <summary>
        /// Reference to the purchase item that created this batch
        /// </summary>
        public int? PurchaseItemId { get; set; }
        public PurchaseItem? PurchaseItem { get; set; }

        /// <summary>
        /// Batch number for reference (e.g., BATCH-2026-01-29-A)
        /// </summary>
        [MaxLength(50)]
        public string? BatchNo { get; set; }

        /// <summary>
        /// Cost rate per unit for this batch
        /// </summary>
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostRate { get; set; }

        /// <summary>
        /// Original quantity when batch was created
        /// </summary>
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalQuantity { get; set; }

        /// <summary>
        /// Remaining quantity available for sale
        /// </summary>
        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal RemainingQuantity { get; set; }

        /// <summary>
        /// Date when this batch was received/created
        /// </summary>
        [Required]
        public DateTime ReceivedDate { get; set; }

        /// <summary>
        /// Expiry date for perishable items (optional)
        /// </summary>
        public DateTime? ExpiryDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
