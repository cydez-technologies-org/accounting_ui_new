namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class PurchaseOrderItemDto
    {
        public int PurchaseOrderItemId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ItemImageUrl { get; set; }
        public string ItemCode { get; set; } = string.Empty;

        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal SaleRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Cost { get; set; }
        public decimal CostInc { get; set; }
        public decimal Gross { get; set; }

        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }

        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public string? TaxType { get; set; }

        public decimal LineTotal { get; set; }

        public bool SaleTaxInclusive { get; set; }
        public bool PurchaseTaxInclusive { get; set; }

        // VARIANT SUPPORT
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public string? VariantName { get; set; }

        // SERIAL NUMBER TRACKING
        public bool SerialNumberAvailable { get; set; }
    }
}
