using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class GeneralSettings
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        public bool SwitchToRegionalLanguage { get; set; } = false;

        public bool NegativeStockEntry { get; set; } = false;

        public bool ShowCashReceived { get; set; } = false;

        public bool ShowCashBalance { get; set; } = false;

        public bool ReceiptPreview { get; set; } = false;

        public bool PrintPreviewScreen { get; set; } = false;

        public bool ShowVariantType { get; set; } = false;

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

        /// <summary>
        /// Table order wait time in minutes before status changes to OrderDelay.
        /// Default is 30 minutes.
        /// </summary>
        public int TableOrderWaitTime { get; set; } = 30;

        /// <summary>
        /// Shop opening time (e.g., 09:00 for 9 AM, 14:00 for 2 PM)
        /// Business day runs from opening time to next day's opening time (full 24 hours).
        /// </summary>
        public TimeSpan? ShopOpeningTime { get; set; }

        public bool KotSettleBillPrint { get; set; } = false;

        public bool RentalMode { get; set; } = false;

        public bool RentalItemShowSale { get; set; } = false;

        public bool CashDiscount { get; set; } = false;

        public bool InvoiceDiscount { get; set; } = false;

        public bool PurchaseInvoiceDiscount { get; set; } = false;

        public bool SalesmanSelection { get; set; } = false;

        public bool WeighingScaleReading { get; set; } = false;

        public bool WaiterAllowSettleBill { get; set; } = false;

        public bool GridSalesValueInclusive { get; set; } = true;

        public bool TransportDetailsMode { get; set; } = false;

        public bool BillAmountRoundOff { get; set; } = false;

        public bool IceProductionMode { get; set; } = false;

        public bool ServiceCharge { get; set; } = false;

        public bool CashDiscountInGenerateBill { get; set; } = false;

        // "English", "Arabic" or "English And Arabic"
        [MaxLength(20)]
        public string InvoiceLanguage { get; set; } = "English";

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
