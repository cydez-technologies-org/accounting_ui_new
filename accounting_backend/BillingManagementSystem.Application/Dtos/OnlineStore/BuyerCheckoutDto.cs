using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    public class BuyerCheckoutRequestDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public int DeliveryAddressId { get; set; }

        [MaxLength(500)]
        public string? DeliveryNote { get; set; }
    }

    public class BuyerOrderItemDto
    {
        public int OnlineCatalogItemId { get; set; }
        public int? OnlineCatalogItemVariantId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantLabel { get; set; }
        public string? UnitLabel { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class BuyerOrderResponseDto
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal SubTotal { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal HandlingFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string? StoreName { get; set; }
        public string? BranchName { get; set; }
        public string? StorePhoneNumber { get; set; }
        public string ReceiverName { get; set; } = string.Empty;
        public string ReceiverPhone { get; set; } = string.Empty;
        public string DeliveryAddress { get; set; } = string.Empty;
        public double? DeliveryLatitude { get; set; }
        public double? DeliveryLongitude { get; set; }
        public string? DeliveryInstructions { get; set; }
        public string? DeliveryNote { get; set; }
        public DateTime PlacedAt { get; set; }
        public List<BuyerOrderItemDto> Items { get; set; } = new();
    }

    public class BuyerOrderSummaryDto
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public int ItemCount { get; set; }
        public DateTime PlacedAt { get; set; }
        public string? StoreName { get; set; }
        public string? BranchName { get; set; }
        public string? StorePhoneNumber { get; set; }
    }

    // Admin side
    public class AdminOrderSummaryDto
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string BuyerUserId { get; set; } = string.Empty;
        public string BuyerName { get; set; } = string.Empty;
        public string BuyerPhone { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public int ItemCount { get; set; }
        public DateTime PlacedAt { get; set; }
        public double? DeliveryLatitude { get; set; }
        public double? DeliveryLongitude { get; set; }
        public string? DeliveryAddress { get; set; }
    }

    public class UpdateOrderStatusDto
    {
        [Required]
        public BuyerOrderStatus Status { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }
    }
}
