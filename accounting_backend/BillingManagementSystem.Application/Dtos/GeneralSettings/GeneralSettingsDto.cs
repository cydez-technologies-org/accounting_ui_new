namespace BillingManagementSystem.Application.Dtos.GeneralSettings
{
    public class GeneralSettingsDto
    {
        public int BranchId { get; set; }
        public string? BranchName { get; set; }
        public string? RegionalLanguage { get; set; }
        public bool SwitchToRegionalLanguage { get; set; }
        public bool NegativeStockEntry { get; set; }
        public bool ShowCashReceived { get; set; }
        public bool ShowCashBalance { get; set; }
        public bool ReceiptPreview { get; set; }
        public bool PrintPreviewScreen { get; set; }
        public bool ShowVariantType { get; set; }
        public int KotReceiptPrintCount { get; set; }
        public int CashReceiptPrintCount { get; set; }
        public int DineinReceiptPrintCount { get; set; }
        public int DineinAcReceiptPrintCount { get; set; }
        public int TakeawayReceiptPrintCount { get; set; }
        public int DeliveryReceiptPrintCount { get; set; }
        public int QuickBillReceiptPrintCount { get; set; }
        public bool SendKotToKitchen { get; set; }
        public bool TakeawayKotToKitchen { get; set; }
        public bool DeliveryKotToKitchen { get; set; }
        public bool QuickBillKotToKitchen { get; set; }
        public bool SendCashReceipt { get; set; }
        public bool EnableTakeawayUpdate { get; set; }
        public int TableOrderWaitTime { get; set; }
        public string? ShopOpeningTime { get; set; }
        public bool KotSettleBillPrint { get; set; }
        public bool RentalMode { get; set; }
        public bool RentalItemShowSale { get; set; }
        public bool CashDiscount { get; set; }
        public bool InvoiceDiscount { get; set; }
        public bool PurchaseInvoiceDiscount { get; set; }
        public string InvoiceLanguage { get; set; } = "English";
        public List<OrderTypeSettingDto> OrderTypeSettings { get; set; } = new();
    }

    public class OrderTypeSettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
    }
}
