using System;

namespace BillingManagementSystem.Domain.Models
{
    public class OpeningStock
    {
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        
        /// <summary>
        /// Optional variant ID for Feature variants (null for items without variants or Qty variants)
        /// </summary>
        public int? VariantId { get; set; }
        public ItemVariant? Variant { get; set; }
        
        public decimal Quantity { get; set; }
        public decimal Cost { get; set; }
        public DateTime OpeningDate { get; set; }
        public bool IsLocked { get; set; }
    }
}