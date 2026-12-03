using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Tracks daily cash drawer closing/reconciliation for each branch
    /// </summary>
    public class DayEndClosing
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// The date this closing is for (date only, no time)
        /// </summary>
        [Required]
        public DateTime ClosingDate { get; set; }

        public int? StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }

        public int BranchId { get; set; }

        [ForeignKey(nameof(BranchId))]
        public virtual Branch? Branch { get; set; }

        /// <summary>
        /// Net cash on hand calculated by the system (Opening + Inflows - Outflows)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal NetCashOnHand { get; set; }

        /// <summary>
        /// Ledger ID to which cash was transferred at closing (e.g., Bank, Safe, Owner)
        /// </summary>
        public int? TransferLedgerId { get; set; }

        [ForeignKey(nameof(TransferLedgerId))]
        public virtual Ledger? TransferLedger { get; set; }

        /// <summary>
        /// Name of the ledger for display
        /// </summary>
        [MaxLength(200)]
        public string? TransferLedgerName { get; set; }

        /// <summary>
        /// Amount transferred to the selected ledger
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TransferAmount { get; set; }

        /// <summary>
        /// Cash remaining after transfer (NetCashOnHand - TransferAmount)
        /// This becomes next day's opening cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal RemainingCash { get; set; }

        /// <summary>
        /// Payment voucher ID created for the transfer
        /// </summary>
        public int? PaymentVoucherId { get; set; }

        /// <summary>
        /// Optional notes explaining any difference or remarks
        /// </summary>
        [MaxLength(500)]
        public string? Notes { get; set; }

        /// <summary>
        /// User ID who performed the closing
        /// </summary>
        [MaxLength(450)]
        public string? ClosedByUserId { get; set; }

        [ForeignKey(nameof(ClosedByUserId))]
        public virtual ApplicationUser? ClosedByUser { get; set; }

        /// <summary>
        /// Name of the user who closed (for display)
        /// </summary>
        [MaxLength(200)]
        public string? ClosedByName { get; set; }

        /// <summary>
        /// Timestamp when the closing was recorded
        /// </summary>
        public DateTime ClosedAt { get; set; }

        /// <summary>
        /// The opening cash for this day (previous day's actual counted cash)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal OpeningCash { get; set; }

        /// <summary>
        /// Total sales in cash for the day
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalSalesCash { get; set; }

        /// <summary>
        /// Total sales returns refunded in cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalReturnsCash { get; set; }

        /// <summary>
        /// Total purchases paid in cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPurchasesCash { get; set; }

        /// <summary>
        /// Total purchase returns received in cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPurchaseReturnsCash { get; set; }

        /// <summary>
        /// Total receipt vouchers in cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalReceiptsCash { get; set; }

        /// <summary>
        /// Total payment vouchers in cash
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPaymentsCash { get; set; }

        /// <summary>
        /// Status: Open, Closed, Adjusted
        /// </summary>
        [MaxLength(20)]
        public string Status { get; set; } = "Closed";
    }
}
