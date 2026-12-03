using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Represents a temporarily held/parked cart in POS
    /// </summary>
    public class HeldCart
    {
        [Key]
        public int Id { get; set; }

        // Multi-tenant
        public int StoreId { get; set; }
        public int? BranchId { get; set; }

        // Optional customer association
        public int? CustomerId { get; set; }
        [ForeignKey("CustomerId")]
        public virtual Customer? Customer { get; set; }

        // Cart metadata
        [MaxLength(100)]
        public string? Reference { get; set; } // Optional label like "Table 5", "John's order"

        [MaxLength(500)]
        public string? Notes { get; set; }

        // Payment info (saved for when cart is restored)
        [MaxLength(50)]
        public string? PaymentMethod { get; set; }

        // Held by which user
        [MaxLength(450)]
        public string? HeldByUserId { get; set; }
        [ForeignKey("HeldByUserId")]
        public virtual ApplicationUser? HeldByUser { get; set; }

        // Timestamps
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? ExpiresAt { get; set; } // Optional expiration

        // Items in the held cart
        public virtual ICollection<HeldCartItem>? Items { get; set; }
    }

    /// <summary>
    /// Individual item in a held cart
    /// </summary>
    public class HeldCartItem
    {
        [Key]
        public int Id { get; set; }

        public int HeldCartId { get; set; }
        [ForeignKey("HeldCartId")]
        public virtual HeldCart? HeldCart { get; set; }

        public int ItemId { get; set; }
        [ForeignKey("ItemId")]
        public virtual Item? Item { get; set; }

        public int? VariantId { get; set; }
        [ForeignKey("VariantId")]
        public virtual ItemVariant? Variant { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal? DiscountPercent { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Amount { get; set; }

        [MaxLength(20)]
        public string? GstType { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Multiplier { get; set; } = 1;
    }
}
