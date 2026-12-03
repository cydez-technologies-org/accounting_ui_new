using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.SalesReturn
{
    public class UpdateSalesReturnDto
    {
        public int Id { get; set; }
        public DateTime ReturnDate { get; set; }
        public RefundMethod RefundMethod { get; set; }
        public List<UpdateSalesReturnItemDto> Items { get; set; } = new List<UpdateSalesReturnItemDto>();
    }

    public class UpdateSalesReturnItemDto
    {
        public int? Id { get; set; }  // Null for new items
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? Remarks { get; set; }
    }
}