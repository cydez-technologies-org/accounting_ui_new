using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Records stock adjustment history for audit trail
    /// </summary>
    public class StockAdjustment
    {
        public int Id { get; set; }
        public string? StockAdjustmentCode { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        
        /// <summary>
        /// Optional variant ID for Feature variants
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }
        
        [Column(TypeName = "decimal(18,3)")]
        public decimal PreviousStock { get; set; }
        
        [Column(TypeName = "decimal(18,3)")]
        public decimal NewStock { get; set; }
        
        [Column(TypeName = "decimal(18,3)")]
        public decimal Difference { get; set; }
        
        public string Reason { get; set; } = string.Empty;
        
        public DateTime AdjustmentDate { get; set; }
        
        public int? AdjustedByUserId { get; set; }
    }
}
