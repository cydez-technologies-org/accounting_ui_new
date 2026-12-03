using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class LaundryOrderDto
    {
        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public DateTime? OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string? ServiceType { get; set; }
        public string? Status { get; set; } = "collected";

        public decimal AdvancepaymentAmount { get; set; }
        public string? AdvancepaymentMethod { get; set; }
        public List<LaundryOrderPaymentDetailDto>? AdvancepaymentDetails { get; set; }

        public decimal? DiscountAmount { get; set; }
        public decimal? BalanceDue { get; set; }
        public decimal? ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal? VoucherAmount { get; set; }
        public string? PaymentMethod { get; set; }
        public List<LaundryOrderPaymentDetailDto>? PaymentDetails { get; set; }

        public List<LaundryOrderItemDto> Items { get; set; } = new();

        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string? TaxType { get; set; }
        public string? SaleType { get; set; } = "laundry";
    }

    public class LaundryOrderItemDto
    {
        public int? ItemId { get; set; }
        public string? ItemName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }
        public string? Note { get; set; }
    }

    public class LaundryOrderPaymentDetailDto
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class LaundryOrderResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int LaundryOrderId { get; set; }
        public string? ReferenceNo { get; set; }
    }

    public class LaundryOrderListDto
    {
        public int Id { get; set; }
        public string? ReferenceNo { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int? BranchId { get; set; }
        public DateTime? OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string? ServiceType { get; set; }
        public string Status { get; set; } = "collecting";
        public decimal AdvancePaymentAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public decimal ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal VoucherAmount { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string Invoice { get; set; } = "not generated";
    }

    public class LaundryOrderDetailDto
    {
        public int Id { get; set; }
        public string? ReferenceNo { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int? BranchId { get; set; }
        public DateTime? OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string? ServiceType { get; set; }
        public string Status { get; set; } = "collecting";
        public decimal AdvancePaymentAmount { get; set; }
        public string? AdvancePaymentMethod { get; set; }
        public List<LaundryOrderPaymentDetailDto>? AdvancePaymentDetails { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public decimal ExcessAmount { get; set; }
        public string? ExcessAmountVoucher { get; set; }
        public decimal VoucherAmount { get; set; }
        public string? PaymentMethod { get; set; }
        public List<LaundryOrderPaymentDetailDto>? PaymentDetails { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string? TaxType { get; set; }
        public string SaleType { get; set; } = "laundry";
        public string Invoice { get; set; } = "not generated";
        public List<LaundryOrderItemDto>? Items { get; set; }
    }

    public class LaundryStatusUpdateDto
    {
        public string Status { get; set; } = string.Empty;
    }

    public class LaundryOrderPagedResult
    {
        public List<LaundryOrderListDto> Data { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }
}
