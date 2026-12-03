using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class RentalSaleDto
    {
        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }
        public List<RentalSaleItemDto> Items { get; set; } = new();

        [JsonPropertyName("billDate")]
        public DateTime? BillDate { get; set; }

        public decimal AdvancepaymentAmount { get; set; }
        public string? AdvancepaymentMethod { get; set; }
        public List<RentalSalePaymentDetailDto>? AdvancepaymentDetails { get; set; }

        public DateTime? ReturnDate { get; set; }
        public string? ReturnTime { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? BalanceDue { get; set; }
        public decimal? ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal? VoucherAmount { get; set; }
        public string? PaymentMethod { get; set; }
        public List<RentalSalePaymentDetailDto>? PaymentDetails { get; set; }

        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string? TaxType { get; set; }
        public string? SaleType { get; set; } = "rentalsale";
        public string? Status { get; set; } = "pending";
    }

    public class RentalSaleItemDto
    {
        public int ItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal? DiscountPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public int? VariantId { get; set; }
        public decimal? Multiplier { get; set; }
        public List<string>? SerialNumbers { get; set; }
    }

    public class RentalSalePaymentDetailDto
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class RentalSaleResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int RentalSaleId { get; set; }
        public string? ReferenceNo { get; set; }
    }

    public class RentalSaleListDto
    {
        public int Id { get; set; }
        public string? ReferenceNo { get; set; }
        public string? CustomerName { get; set; }
        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }
        public DateTime? BillDate { get; set; }
        public DateTime? ReturnDate { get; set; }
        public string? ReturnTime { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public decimal ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal VoucherAmount { get; set; }
        public decimal AdvancePaymentAmount { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = "pending";
        public string Invoice { get; set; } = "not generated";
        public decimal TotalRentalAmount => ExcessAmount > 0
            ? AdvancePaymentAmount - ExcessAmount
            : AdvancePaymentAmount + BalanceDue + DiscountAmount;
        public decimal NetAmount => TotalRentalAmount - AdvancePaymentAmount - DiscountAmount;
    }

    public class RentalSaleDetailDto
    {
        public int Id { get; set; }
        public string? ReferenceNo { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? BranchId { get; set; }
        public DateTime? BillDate { get; set; }
        public DateTime? ReturnDate { get; set; }
        public string? ReturnTime { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public decimal ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal VoucherAmount { get; set; }
        public decimal AdvancePaymentAmount { get; set; }
        public string? AdvancePaymentMethod { get; set; }
        public List<RentalSalePaymentDetailDto>? AdvancePaymentDetails { get; set; }
        public string? PaymentMethod { get; set; }
        public List<RentalSalePaymentDetailDto>? PaymentDetails { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string? TaxType { get; set; }
        public string SaleType { get; set; } = "rentalsale";
        public string Status { get; set; } = "pending";
        public string Invoice { get; set; } = "not generated";
        public decimal TotalRentalAmount => ExcessAmount > 0
            ? AdvancePaymentAmount - ExcessAmount
            : AdvancePaymentAmount + BalanceDue + DiscountAmount;
        public decimal NetAmount => TotalRentalAmount - AdvancePaymentAmount - DiscountAmount;
        public List<RentalSaleItemDetailDto>? Items { get; set; }
    }

    public class RentalSaleItemDetailDto
    {
        public int ItemId { get; set; }
        public string? ItemName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; }
        public List<string>? SerialNumbers { get; set; }
        public string? SACCode { get; set; }
        public string? Unit { get; set; }
    }

    public class RentalSalePagedResult
    {
        public List<RentalSaleListDto> Data { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }
}
