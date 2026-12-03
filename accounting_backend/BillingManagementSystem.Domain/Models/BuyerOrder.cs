using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public enum BuyerOrderStatus
    {
        Pending = 0,
        Confirmed = 1,
        Processing = 2,
        OutForDelivery = 3,
        Delivered = 4,
        Cancelled = 5
    }

    public class BuyerOrder
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string OrderNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(450)]
        public string BuyerUserId { get; set; } = string.Empty;

        public int StoreId { get; set; }

        public int BranchId { get; set; }

        // Payment
        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = "COD";

        public BuyerOrderStatus Status { get; set; } = BuyerOrderStatus.Pending;

        // Amounts
        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DeliveryFee { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal HandlingFee { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        // Delivery address snapshot (copied at checkout so history is preserved)
        [MaxLength(200)]
        public string ReceiverName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string ReceiverPhone { get; set; } = string.Empty;

        [MaxLength(300)]
        public string HouseFlatFloor { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? BuildingStreet { get; set; }

        [MaxLength(300)]
        public string AreaLocality { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(20)]
        public string? Pincode { get; set; }

        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        [MaxLength(500)]
        public string? DeliveryInstructions { get; set; }

        [MaxLength(500)]
        public string? DeliveryNote { get; set; }

        public DateTime PlacedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        /// <summary>
        /// Set when this order has been converted to a POS sale.
        /// </summary>
        public int? LinkedSalesId { get; set; }

        public virtual ICollection<BuyerOrderItem> Items { get; set; } = new List<BuyerOrderItem>();
    }

    public class BuyerOrderItem
    {
        [Key]
        public int Id { get; set; }

        public int BuyerOrderId { get; set; }

        public int OnlineCatalogItemId { get; set; }

        public int? OnlineCatalogItemVariantId { get; set; }

        [MaxLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? VariantLabel { get; set; }

        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        public int Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }

        public virtual BuyerOrder BuyerOrder { get; set; } = null!;
    }
}
