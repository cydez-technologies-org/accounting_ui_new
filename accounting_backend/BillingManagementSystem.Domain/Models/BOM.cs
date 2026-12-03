using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class BOM
    {
        [Key]
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }
        [Required]
        public string Name { get; set; } = string.Empty;
        public List<BOMFinalProduct> FinalProducts { get; set; } = new();
        public List<BOMRawMaterial> RawMaterials { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class BOMFinalProduct
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int BOMId { get; set; }
        public BOM? BOM { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        public int? VariantId { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal Qty { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }
    }

    public class BOMRawMaterial
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int BOMId { get; set; }
        public BOM? BOM { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        public int? VariantId { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal Qty { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }
    }
}
