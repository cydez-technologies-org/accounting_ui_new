using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.Pos
{
    /// <summary>
    /// DTO for creating/holding a cart
    /// </summary>
    public class HoldCartDto
    {
        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }
        public string? Reference { get; set; } // Optional label like "Table 5"
        public string? Notes { get; set; }
        public string? PaymentMethod { get; set; }
        public required List<SaleItemDto> Items { get; set; }
    }

    /// <summary>
    /// DTO for held cart response
    /// </summary>
    public class HeldCartDto
    {
        public int Id { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public string? PaymentMethod { get; set; }
        public string? HeldByUserId { get; set; }
        public string? HeldByUserName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public decimal TotalAmount { get; set; }
        public int ItemCount { get; set; }
        public List<HeldCartItemDto> Items { get; set; } = new();
    }

    /// <summary>
    /// DTO for held cart item response
    /// </summary>
    public class HeldCartItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string? ItemName { get; set; }
        public string? ItemCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal? DiscountPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public decimal Multiplier { get; set; }
        public decimal CurrentStock { get; set; } // Current stock when retrieving
        public bool IsAvailable { get; set; } // Whether item is still active
    }

    /// <summary>
    /// Result DTO for hold cart operations
    /// </summary>
    public class HoldCartResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int? HeldCartId { get; set; }
        public HeldCartDto? HeldCart { get; set; }
    }
}
