namespace BillingManagementSystem.Application.Dtos.Kot
{
    /// <summary>
    /// Rich response from settle-bill — includes all KOT details, billed items, removed items, and payment info.
    /// </summary>
    public class KotSettleResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;

        // Sale info
        public int? SaleId { get; set; }
        public string? BillNo { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal Discount { get; set; }
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
        public string? PaymentMethod { get; set; }

        // Customer info
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }

        // KOT summary
        public List<SettledKotDto> Kots { get; set; } = new();

        // Items that were billed
        public List<SettledItemDto> BilledItems { get; set; } = new();

        // Items that were removed during settlement (food issues)
        public List<RemovedItemDto> RemovedItems { get; set; } = new();
    }

    public class SettledKotDto
    {
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string? TableNo { get; set; }
        public int? OrderTypeId { get; set; }
        public string? OrderTypeName { get; set; }
        public string? WaiterName { get; set; }
        public string? KotNote { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SettledItemDto
    {
        public int KotItemId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public string? Note { get; set; }
    }

    public class RemovedItemDto
    {
        public int KotItemId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal RemovedQuantity { get; set; }
        public decimal OriginalQuantity { get; set; }
        public string? Reason { get; set; }
    }
}
