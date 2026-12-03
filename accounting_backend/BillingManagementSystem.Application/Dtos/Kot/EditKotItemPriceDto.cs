namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class EditKotItemPriceEntry
    {
        public int KotItemId { get; set; }
        public decimal NewRate { get; set; }
    }

    public class EditKotItemPriceDto
    {
        public List<EditKotItemPriceEntry> Items { get; set; } = new();
    }

    public class EditKotItemPriceResultEntry
    {
        public int KotItemId { get; set; }
        public decimal OldRate { get; set; }
        public decimal NewRate { get; set; }
        public decimal NewAmount { get; set; }
    }

    public class EditKotItemPriceResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public List<EditKotItemPriceResultEntry> UpdatedItems { get; set; } = new();
        public decimal KotSubtotal { get; set; }
        public decimal KotTax { get; set; }
        public decimal KotTotal { get; set; }
    }
}
