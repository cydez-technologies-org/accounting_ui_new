namespace BillingManagementSystem.Application.Dtos.GeneralSettings
{
    public class CreateUpdateGeneralSettingsDto
    {
        public int BranchId { get; set; }
        public bool SwitchToRegionalLanguage { get; set; }
        public bool NegativeStockEntry { get; set; }
        public bool ShowCashReceived { get; set; }
        public bool ShowCashBalance { get; set; }
        public bool ReceiptPreview { get; set; }
        public bool PrintPreviewScreen { get; set; }
        public bool ShowVariantType { get; set; }
        public int KotReceiptPrintCount { get; set; } = 1;
        public int CashReceiptPrintCount { get; set; } = 1;
        public int DineinReceiptPrintCount { get; set; } = 1;
        public int DineinAcReceiptPrintCount { get; set; } = 1;
        public int TakeawayReceiptPrintCount { get; set; } = 1;
        public int DeliveryReceiptPrintCount { get; set; } = 1;
        public int QuickBillReceiptPrintCount { get; set; } = 1;
        public bool SendKotToKitchen { get; set; } = true;
        public bool TakeawayKotToKitchen { get; set; } = true;
        public bool DeliveryKotToKitchen { get; set; } = true;
        public bool QuickBillKotToKitchen { get; set; } = true;
        public bool SendCashReceipt { get; set; } = true;
        public bool EnableTakeawayUpdate { get; set; } = true;
        public int TableOrderWaitTime { get; set; } = 30;
        public string? ShopOpeningTime { get; set; }
        public bool KotSettleBillPrint { get; set; } = false;
        public bool RentalMode { get; set; } = false;
        public bool RentalItemShowSale { get; set; } = false;
        public bool CashDiscount { get; set; } = false;
        public bool InvoiceDiscount { get; set; } = false;
        public bool PurchaseInvoiceDiscount { get; set; } = false;
        public string InvoiceLanguage { get; set; } = "English";
        public List<UpdateOrderTypeSettingDto>? OrderTypeSettings { get; set; }
    }

    public class UpdateOrderTypeSettingDto
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
    }
}
