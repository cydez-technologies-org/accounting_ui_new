namespace BillingManagementSystem.Application.Dtos.DeliveryItemNote
{
    public class CreateDeliveryItemNoteDto
    {
        public int? BranchId { get; set; }
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public List<CreateDeliveryItemNoteItemDto> Items { get; set; } = new();
    }

    public class CreateDeliveryItemNoteItemDto
    {
        public int ItemId { get; set; }
        public decimal WastageQty { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}
