using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class ReceiptVoucher
    {
        [Key]
        public int ReceiptVoucherId { get; set; }

        public int StoreId { get; set; }

        public int BranchId { get; set; }

        [Required]
        [MaxLength(50)]
        public string VoucherNo { get; set; } = string.Empty;

        public DateTime VoucherDate { get; set; }

        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = "CASH"; // CASH, BANK, CHEQUE, UPI

        [MaxLength(10)]
        public string TransactionType { get; set; } = "Debit"; // Debit or Credit

        public int PaymentLedgerId { get; set; } // Cash/Bank ledger to which payment is received

        public decimal TotalAmount { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        public DateTime CreatedDate { get; set; }

        public string? CreatedByUserId { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string? UpdatedByUserId { get; set; }

        // Navigation properties
        [ForeignKey("StoreId")]
        public Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public Branch? Branch { get; set; }

        [ForeignKey("PaymentLedgerId")]
        public Ledger? PaymentLedger { get; set; }

        [ForeignKey("CreatedByUserId")]
        public ApplicationUser? CreatedByUser { get; set; }

        [ForeignKey("UpdatedByUserId")]
        public ApplicationUser? UpdatedByUser { get; set; }

        public ICollection<ReceiptVoucherEntry> Entries { get; set; } = new List<ReceiptVoucherEntry>();
    }

    public class ReceiptVoucherEntry
    {
        [Key]
        public int ReceiptVoucherEntryId { get; set; }

        public int ReceiptVoucherId { get; set; }

        public int LedgerId { get; set; }

        [MaxLength(500)]
        public string? Narration { get; set; }

        public decimal Amount { get; set; }

        // Navigation properties
        [ForeignKey("ReceiptVoucherId")]
        public ReceiptVoucher? ReceiptVoucher { get; set; }

        [ForeignKey("LedgerId")]
        public Ledger? Ledger { get; set; }
    }
}
