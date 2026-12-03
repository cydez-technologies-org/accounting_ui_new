using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class ProductionEntry
    {
        [Key]
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }
        [Required]
        public string PENumber { get; set; } = string.Empty;
        [Required]
        public DateTime Date { get; set; }
        public string? Reference { get; set; }
        public int? BOMId { get; set; }
        public BOM? BOM { get; set; }
        public List<ProductionFinalProductItem> FinalProductItems { get; set; } = new();
        public List<ProductionRawMaterialItem> RawMaterialItems { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class ProductionFinalProductItem
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int ProductionEntryId { get; set; }
        public ProductionEntry? ProductionEntry { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        public int? VariantId { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal Qty { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }
        public decimal CurrentStock { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }

    public class ProductionRawMaterialItem
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int ProductionEntryId { get; set; }
        public ProductionEntry? ProductionEntry { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        public int? VariantId { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal Qty { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }
        public decimal CurrentStock { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}
