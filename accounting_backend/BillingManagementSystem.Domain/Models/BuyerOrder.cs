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

        /// <summary>GST added on top of the item prices (items priced without tax). Part of <see cref="TotalAmount"/>.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; } = 0;

        /// <summary>GST already inside the item prices (tax-inclusive items). For the bill only; not added again.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxIncludedAmount { get; set; } = 0;

        // How the order reaches the shopper
        /// <summary><see cref="BuyerOrderFulfilment"/>: Delivery (to the address below) or Pickup (shopper collects at the branch).</summary>
        [Required]
        [MaxLength(20)]
        public string Fulfilment { get; set; } = BuyerOrderFulfilment.Delivery;

        /// <summary>Delivery orders: the delivery rule used (DeliveryAreas.Id).</summary>
        public int? DeliveryAreaId { get; set; }

        /// <summary>Delivery orders: LocalDelivery or Courier (<see cref="DeliveryMethods"/>).</summary>
        [MaxLength(20)]
        public string? DeliveryMethod { get; set; }

        /// <summary>Promised time as shown to the shopper, e.g. "30–45 minutes", "2–3 days"; for pickup, "Ready in 2 hours".</summary>
        [MaxLength(50)]
        public string? DeliveryTimeText { get; set; }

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

    public static class BuyerOrderFulfilment
    {
        public const string Delivery = "Delivery";
        public const string Pickup = "Pickup";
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

        /// <summary>GST rate of the line at order time (0 when the item has none).</summary>
        [Column(TypeName = "decimal(5,2)")]
        public decimal TaxPercent { get; set; } = 0;

        /// <summary>True when <see cref="UnitPrice"/> already includes GST.</summary>
        public bool TaxInclusive { get; set; } = false;

        public virtual BuyerOrder BuyerOrder { get; set; } = null!;
    }
}
