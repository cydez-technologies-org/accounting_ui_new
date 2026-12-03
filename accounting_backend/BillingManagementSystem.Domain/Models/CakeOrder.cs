using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public enum CakeOrderStatus
    {
        Pending = 0,
        Completed = 1,
        Cancelled = 2
    }

    public class CakeOrder
    {
        public int Id { get; set; }

        [MaxLength(50)]
        public string OrderNo { get; set; } = string.Empty;

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }

        [MaxLength(200)]
        public string CustomerName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string CustomerPhone { get; set; } = string.Empty;

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public DateTime DeliveryDate { get; set; }

        [MaxLength(100)]
        public string? DeliveryTime { get; set; }

        [MaxLength(100)]
        public string? EventType { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AdvanceAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceAmount { get; set; }

        [MaxLength(50)]
        public string? AdvancePaymentMethod { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        public CakeOrderStatus Status { get; set; } = CakeOrderStatus.Pending;

        public int? SalesHeaderId { get; set; }

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<CakeOrderItem> Items { get; set; } = new List<CakeOrderItem>();
    }

    public class CakeOrderItem
    {
        public int Id { get; set; }
        public int CakeOrderId { get; set; }

        // Reference to existing Item (for HSN, tax, billing)
        //existing Item (for HSN, tax, billing)
        public int? ItemId { get; set; }
        public virtual Item? Item { get; set; }

        [MaxLength(200)]
        public string CakeName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? CakeFlavour { get; set; }

        [MaxLength(50)]
        public string Weight { get; set; } = string.Empty;

        public int Quantity { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CustomizationCharge { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(200)]
        public string? CakeDesign { get; set; }

        [MaxLength(500)]
        public string? CustomizationDetails { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        public virtual CakeOrder CakeOrder { get; set; } = null!;
    }
}
