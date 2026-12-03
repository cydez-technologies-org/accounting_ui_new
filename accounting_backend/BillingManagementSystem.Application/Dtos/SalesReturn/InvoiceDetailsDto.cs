using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.SalesReturn
{
    public class InvoiceDetailsDto
    {
        public int InvoiceId { get; set; }
        public string BillNo { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; }
        public DateTime BillDates { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string PaymentMethod { get; set; }
        public List<InvoiceItemDto> Items { get; set; }
    }

    public class InvoiceItemDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal AlreadyReturnedQuantity { get; set; }
        public decimal AvailableForReturn { get; set; }
    }
}
