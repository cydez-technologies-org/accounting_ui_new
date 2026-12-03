namespace BillingManagementSystem.Application.Dtos.Reports
{
    /// <summary>
    /// Day End Report containing sales summary and cash flow details
    /// </summary>
    public class DayEndReportDto
    {
        /// <summary>
        /// The date for which the report is generated
        /// </summary>
        public DateTime ReportDate { get; set; }

        /// <summary>
        /// Whether this day has already been closed
        /// </summary>
        public bool IsClosed { get; set; }

        /// <summary>
        /// The closing record ID if the day was closed
        /// </summary>
        public int? ClosingId { get; set; }

        /// <summary>
        /// Shop opening time (HH:mm format, e.g. "09:00", "14:00")
        /// </summary>
        public string? ShopOpeningTime { get; set; }

        /// <summary>
        /// Whether day end closing is allowed right now
        /// </summary>
        public bool CanCloseDayEnd { get; set; }

        /// <summary>
        /// Today's cash summary (excludes opening cash)
        /// </summary>
        public CashSummaryDto CashSummary { get; set; } = new();

        /// <summary>
        /// Sales summary section
        /// </summary>
        public SalesSummaryDto SalesSummary { get; set; } = new();

        /// <summary>
        /// Cash flow summary section
        /// </summary>
        public CashFlowSummaryDto CashFlowSummary { get; set; } = new();
    }

    /// <summary>
    /// Cash movement for the report day only
    /// </summary>
    public class CashSummaryDto
    {
        /// <summary>
        /// Net cash for today = cash inflows - cash outflows (NetCashOnHand - OpeningCash)
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("todaytotalcash")]
        public decimal TodayTotalCash { get; set; }
    }

    /// <summary>
    /// Sales summary with totals for sales, returns, tax, discount, etc.
    /// </summary>
    public class SalesSummaryDto
    {
        /// <summary>
        /// Total gross sales amount (before returns, discount, etc.)
        /// </summary>
        public decimal TotalSales { get; set; }

        /// <summary>
        /// Total sales return amount
        /// </summary>
        public decimal TotalReturn { get; set; }

        /// <summary>
        /// Total additional charges (delivery, service charges, etc.)
        /// </summary>
        public decimal TotalCharges { get; set; }

        /// <summary>
        /// Total discount given
        /// </summary>
        public decimal TotalDiscount { get; set; }

        /// <summary>
        /// Total tax amount (CGST + SGST or IGST)
        /// </summary>
        public decimal TotalTaxAmount { get; set; }

        /// <summary>
        /// Total roundoff adjustments
        /// </summary>
        public decimal TotalRoundOff { get; set; }

        /// <summary>
        /// Net sales = TotalSales - TotalReturn - TotalDiscount + TotalCharges + TotalRoundOff
        /// </summary>
        public decimal NetSales { get; set; }

        public decimal TotalRoomRevenue { get; set; }
    }

    /// <summary>
    /// Cash flow summary with opening balance, transactions by payment method, and closing balance
    /// </summary>
    public class CashFlowSummaryDto
    {
        /// <summary>
        /// Opening cash balance for the day
        /// </summary>
        public decimal OpeningCash { get; set; }

        /// <summary>
        /// Sales received in cash
        /// </summary>
        public decimal SalesInCash { get; set; }

        /// <summary>
        /// Sales on credit (accounts receivable)
        /// </summary>
        public decimal SalesInCredit { get; set; }

        /// <summary>
        /// Sales received via card payment
        /// </summary>
        public decimal SalesInCard { get; set; }

        /// <summary>
        /// Sales received via UPI
        /// </summary>
        public decimal SalesInUpi { get; set; }

        /// <summary>
        /// Sales return refunded in cash
        /// </summary>
        public decimal SalesReturnCash { get; set; }

        /// <summary>
        /// Sales return refunded via card/bank
        /// </summary>
        public decimal SalesReturnCard { get; set; }

        /// <summary>
        /// Sales return issued as credit note
        /// </summary>
        public decimal SalesReturnCreditNote { get; set; }

        /// <summary>
        /// Sales order advance received in cash
        /// </summary>
        public decimal SalesOrderAdvanceCash { get; set; }

        /// <summary>
        /// Sales order advance received via card
        /// </summary>
        public decimal SalesOrderAdvanceCard { get; set; }

        /// <summary>
        /// Purchase payments made in cash
        /// </summary>
        public decimal PurchaseCash { get; set; }

        /// <summary>
        /// Purchase on credit (accounts payable)
        /// </summary>
        public decimal PurchaseCredit { get; set; }

        public decimal PurchaseBank { get; set; }
        public decimal PurchaseUpi { get; set; }

        /// <summary>
        /// Purchase return refunded in cash
        /// </summary>
        public decimal PurchaseReturnCash { get; set; }

        /// <summary>
        /// Purchase return refunded on credit (accounts payable adjustment)
        /// </summary>
        public decimal PurchaseReturnCredit { get; set; }

        /// <summary>
        /// Receipt vouchers received in cash
        /// </summary>
        public decimal ReceiptInCash { get; set; }

        /// <summary>
        /// Payment vouchers paid in cash
        /// </summary>
        public decimal PaymentInCash { get; set; }

        /// <summary>
        /// Receipt vouchers received via bank (BANK / CHEQUE / UPI). Display only — not included in NetCashOnHand.
        /// </summary>
        public decimal ReceiptInBank { get; set; }

        /// <summary>
        /// Payment vouchers paid via bank (BANK / CHEQUE / UPI). Display only — not included in NetCashOnHand.
        /// </summary>
        public decimal PaymentInBank { get; set; }

        public decimal RoomRevenueInCash { get; set; }

        public decimal RoomRevenueInCard { get; set; }

        public decimal RoomRevenueInUpi { get; set; }

        /// <summary>
        /// Net cash on hand = OpeningCash + Cash Inflows - Cash Outflows
        /// </summary>
        public decimal NetCashOnHand { get; set; }
    }

    /// <summary>
    /// Request DTO for saving day end closing
    /// </summary>
    public class SaveDayEndClosingRequest
    {
        /// <summary>
        /// The date being closed (required)
        /// </summary>
        public DateTime ClosingDate { get; set; }

        /// <summary>
        /// Branch ID (required)
        /// </summary>
        public int BranchId { get; set; }

        /// <summary>
        /// Ledger ID to transfer cash to (e.g., Bank, Safe, Owner account)
        /// </summary>
        public int TransferLedgerId { get; set; }

        /// <summary>
        /// The amount of cash to retain as next day's opening balance.
        /// Transfer amount is calculated as: NetCashOnHand - NextDayOpeningBalance
        /// </summary>
        public decimal NextDayOpeningBalance { get; set; }

        /// <summary>
        /// Optional notes/remarks
        /// </summary>
        public string? Notes { get; set; }
    }

    /// <summary>
    /// Response DTO for day end closing record
    /// </summary>
    public class DayEndClosingDto
    {
        public int Id { get; set; }
        public DateTime ClosingDate { get; set; }
        public int BranchId { get; set; }
        public string? BranchName { get; set; }
        
        /// <summary>
        /// Opening cash for this day (previous day's remaining cash)
        /// </summary>
        public decimal OpeningCash { get; set; }

        /// <summary>
        /// Net cash on hand (Opening + Inflows - Outflows)
        /// </summary>
        public decimal NetCashOnHand { get; set; }

        /// <summary>
        /// Ledger to which cash was transferred
        /// </summary>
        public int? TransferLedgerId { get; set; }
        public string? TransferLedgerName { get; set; }

        /// <summary>
        /// Amount transferred to the ledger
        /// </summary>
        public decimal TransferAmount { get; set; }

        /// <summary>
        /// Cash remaining after transfer (becomes next day's opening)
        /// </summary>
        public decimal RemainingCash { get; set; }

        /// <summary>
        /// Payment voucher ID created for the transfer
        /// </summary>
        public int? PaymentVoucherId { get; set; }

        /// <summary>
        /// Details of cash transactions for the day
        /// </summary>
        public decimal TotalSalesCash { get; set; }
        public decimal TotalReturnsCash { get; set; }
        public decimal TotalPurchasesCash { get; set; }
        public decimal TotalPurchaseReturnsCash { get; set; }
        public decimal TotalReceiptsCash { get; set; }
        public decimal TotalPaymentsCash { get; set; }

        public string? Notes { get; set; }
        public string? ClosedByName { get; set; }
        public DateTime ClosedAt { get; set; }
        public string Status { get; set; } = "Closed";
    }
}
