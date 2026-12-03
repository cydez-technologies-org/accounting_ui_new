namespace BillingManagementSystem.Application.Dtos.ReceiptNote
{
    public class CreateReceiptNoteDto
    {
        public int? BranchId { get; set; }
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public List<CreateReceiptNoteItemDto> Items { get; set; } = new();
    }

    public class CreateReceiptNoteItemDto
    {
        public int ItemId { get; set; }
        public decimal ReceiptQty { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}