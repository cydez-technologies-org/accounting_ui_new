using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.SalesReturn
{
    public class CreateSalesReturnDto
    {
        public DateTime ReturnDate { get; set; }
        public required string BillNo { get; set; } // Invoice BillNo like "INV001"
        public RefundMethod RefundMethod { get; set; } = RefundMethod.CashRefund;
        public List<SalesReturnItemDto> Items { get; set; } = new();
    }

    public class SalesReturnItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Tax { get; set; }
        public string? Reason { get; set; }
        public string? Remarks { get; set; }

        /// <summary>
        /// Serial numbers being returned (optional, validated against sold serial numbers)
        /// </summary>
        public List<string>? SerialNumbers { get; set; }
    }
}