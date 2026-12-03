using System;
using System.Collections.Generic;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.SalesReturn
{
    public class SalesReturnResponseDto
    {
        public int Id { get; set; }
        public string ReturnNumber { get; set; } = string.Empty;
        public DateTime ReturnDate { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerPhone { get; set; }
        public string BillNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public RefundMethod RefundMethod { get; set; }

        // Amounts
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal Discount { get; set; }

        // Tax breakdown
        public string? TaxType { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }

        public string? TotalInWords { get; set; }

        public List<SalesReturnItemResponseDto> Items { get; set; } = new();

        // Store/Company Details (for receipt)
        public StoreDetailsDto? StoreDetails { get; set; }

        // Barcode data (Return Number encoded)
        public string? BarcodeData { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? CreatedByUserName { get; set; }
        public string? CreatedByUserEmail { get; set; }
        public string? UpdatedByUserId { get; set; }
        public string? UpdatedByUserName { get; set; }
        public string? UpdatedByUserEmail { get; set; }
    }

    public class SalesReturnItemResponseDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? RegionalName { get; set; }
        public string? HSNCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public decimal Quantity { get; set; }
        public decimal MRP { get; set; }
        public decimal Rate { get; set; }
        public decimal Savings { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? Reason { get; set; }
        public string? Remarks { get; set; }
        public List<string>? SerialNumbers { get; set; }
    }
}
