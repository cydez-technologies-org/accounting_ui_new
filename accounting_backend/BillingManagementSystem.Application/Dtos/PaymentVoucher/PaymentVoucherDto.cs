namespace BillingManagementSystem.Application.Dtos.PaymentVoucher
{
    public class CreatePaymentVoucherDto
    {
        public int BranchId { get; set; }
        public DateTime VoucherDate { get; set; }
        public string PaymentMethod { get; set; } = "Cash"; // Cash, Bank, or UPI
        public string TransactionType { get; set; } = "Debit"; // Debit or Credit
        public string? Remarks { get; set; }
        public List<CreatePaymentVoucherEntryDto> Entries { get; set; } = new();
    }

    public class CreatePaymentVoucherEntryDto
    {
        public int LedgerId { get; set; }
        public string? Narration { get; set; }
        public decimal Amount { get; set; }
    }

    public class UpdatePaymentVoucherDto
    {
        public int BranchId { get; set; }
        public DateTime VoucherDate { get; set; }
        public string PaymentMethod { get; set; } = "Cash"; // Cash, Bank, or UPI
        public string TransactionType { get; set; } = "Debit"; // Debit or Credit
        public string? Remarks { get; set; }
        public List<CreatePaymentVoucherEntryDto> Entries { get; set; } = new();
    }

    public class PaymentVoucherDto
    {
        public int PaymentVoucherId { get; set; }
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string VoucherNo { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string TransactionType { get; set; } = string.Empty;
        public int PaymentLedgerId { get; set; }
        public string PaymentLedgerName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedDate { get; set; }
        public List<PaymentVoucherEntryDto> Entries { get; set; } = new();
    }

    public class PaymentVoucherEntryDto
    {
        public int PaymentVoucherEntryId { get; set; }
        public int LedgerId { get; set; }
        public string LedgerName { get; set; } = string.Empty;
        public string? Narration { get; set; }
        public decimal Amount { get; set; }
    }
}
