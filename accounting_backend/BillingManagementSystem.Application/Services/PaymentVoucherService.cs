using BillingManagementSystem.Application.Dtos.PaymentVoucher;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PaymentVoucherService : IPaymentVoucherService
    {
        private readonly IPaymentVoucherRepository _paymentVoucherRepository;
        private readonly IBranchRepository _branchRepository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;

        public PaymentVoucherService(
            IPaymentVoucherRepository paymentVoucherRepository,
            IBranchRepository branchRepository,
            ITenantService tenantService,
            ApplicationDbContext db)
        {
            _paymentVoucherRepository = paymentVoucherRepository;
            _branchRepository = branchRepository;
            _tenantService = tenantService;
            _db = db;
        }

        public async Task<IEnumerable<PaymentVoucherDto>> GetAllAsync()
        {
            var vouchers = await _paymentVoucherRepository.GetAllAsync();
            return vouchers.Select(MapToDto);
        }

        public async Task<PaymentVoucherDto?> GetByIdAsync(int id)
        {
            var voucher = await _paymentVoucherRepository.GetByIdAsync(id);
            return voucher == null ? null : MapToDto(voucher);
        }

        public async Task<IEnumerable<PaymentVoucherDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            var vouchers = await _paymentVoucherRepository.GetByDateRangeAsync(startDate, endDate);
            return vouchers.Select(MapToDto);
        }

        public async Task<PaymentVoucherDto> CreateAsync(CreatePaymentVoucherDto dto)
        {
            // Validate branch
            var branch = await _branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            var paymentLedger = await PaymentLedgerResolver.GetOrCreateAsync(
                _db, dto.PaymentMethod, _tenantService.GetCurrentStoreId(), branch, _tenantService.GetCountryCode());

            var paymentLedgerId = paymentLedger.Id;

            // Generate voucher number
            var lastVoucherNo = await _paymentVoucherRepository.GetLastVoucherNoAsync();
            var voucherNo = GenerateNextVoucherNo(lastVoucherNo);

            // Calculate total amount
            var totalAmount = dto.Entries.Sum(e => e.Amount);

            var paymentVoucher = new PaymentVoucher
            {
                StoreId = _tenantService.GetCurrentStoreId() ?? 0,
                BranchId = dto.BranchId,
                VoucherNo = voucherNo,
                VoucherDate = dto.VoucherDate,
                PaymentMethod = dto.PaymentMethod,
                TransactionType = dto.TransactionType,
                PaymentLedgerId = paymentLedgerId,
                TotalAmount = totalAmount,
                Remarks = dto.Remarks,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Entries = dto.Entries.Select(e => new PaymentVoucherEntry
                {
                    LedgerId = e.LedgerId,
                    Narration = e.Narration,
                    Amount = e.Amount
                }).ToList()
            };

            var id = await _paymentVoucherRepository.AddAsync(paymentVoucher);

            // Create Journal Entry for the payment voucher
            await CreateJournalEntryAsync(id, voucherNo, dto, paymentLedgerId, totalAmount);

            var created = await _paymentVoucherRepository.GetByIdAsync(id);
            return MapToDto(created!);
        }

        private async Task CreateJournalEntryAsync(int paymentVoucherId, string voucherNo, CreatePaymentVoucherDto dto, int paymentLedgerId, decimal totalAmount)
        {
            // Get payment ledger name for narration
            var paymentLedger = await _db.Ledgers.FindAsync(paymentLedgerId);
            var paymentLedgerName = paymentLedger?.Title ?? dto.PaymentMethod;

            // Get expense ledger names for better narrations
            var entryLedgerIds = dto.Entries.Select(e => e.LedgerId).ToList();
            var ledgerNames = await _db.Ledgers
                .Where(l => entryLedgerIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.Title);

            var journalEntry = new JournalEntry
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                VoucherNo = voucherNo,
                VoucherDate = dto.VoucherDate,
                Description = dto.Remarks ?? "Payment Voucher",
                ReferenceType = "Payment",
                ReferenceId = paymentVoucherId,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Details = new List<JournalEntryDetail>()
            };

            // Entry ledgers based on transaction type (Debit or Credit)
            // Debit = cash paid out (Dr Entry, Cr Cash). Credit = cash received back (Dr Cash, Cr Entry).
            var isDebit = dto.TransactionType.Equals("Debit", StringComparison.OrdinalIgnoreCase);

            foreach (var entry in dto.Entries)
            {
                var entryLedgerName = ledgerNames.GetValueOrDefault(entry.LedgerId, "Ledger");
                var narration = $"Paid by {paymentLedgerName} to {entryLedgerName}";

                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = entry.LedgerId,
                    DebitAmount = isDebit ? entry.Amount : 0,
                    CreditAmount = isDebit ? 0 : entry.Amount,
                    Narration = narration
                });
            }

            // Payment ledger entry (Cash/Bank/UPI)
            // Debit transaction → Cash credited (money going out). Credit → Cash debited (money coming in).
            var ledgerNames2 = dto.Entries
                .Select(e => ledgerNames.GetValueOrDefault(e.LedgerId, "Ledger"))
                .Distinct()
                .ToList();
            var paymentNarration = ledgerNames2.Count == 1
                ? $"Paid by {paymentLedgerName} to {ledgerNames2[0]}"
                : $"Paid by {paymentLedgerName} to {string.Join(", ", ledgerNames2)}";

            // Balance the journal entry
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = paymentLedgerId,
                DebitAmount = isDebit ? 0 : totalAmount,
                CreditAmount = isDebit ? totalAmount : 0,
                Narration = paymentNarration
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        public async Task<bool> UpdateAsync(int id, UpdatePaymentVoucherDto dto)
        {
            var existing = await _paymentVoucherRepository.GetByIdAsync(id);
            if (existing == null)
                return false;

            // Validate branch
            var branch = await _branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            var paymentLedger = await PaymentLedgerResolver.GetOrCreateAsync(
                _db, dto.PaymentMethod, _tenantService.GetCurrentStoreId(), branch, _tenantService.GetCountryCode());

            var paymentLedgerId = paymentLedger.Id;

            // Calculate total amount
            var totalAmount = dto.Entries.Sum(e => e.Amount);

            // Delete existing journal entries for this payment voucher
            var existingJournalEntry = await _db.JournalEntries
                .Include(je => je.Details)
                .FirstOrDefaultAsync(je => je.ReferenceType == "Payment" && je.ReferenceId == id);

            if (existingJournalEntry != null)
            {
                _db.JournalEntryDetails.RemoveRange(existingJournalEntry.Details);
                _db.JournalEntries.Remove(existingJournalEntry);
            }

            existing.BranchId = dto.BranchId;
            existing.VoucherDate = dto.VoucherDate;
            existing.PaymentMethod = dto.PaymentMethod;
            existing.TransactionType = dto.TransactionType;
            existing.PaymentLedgerId = paymentLedgerId;
            existing.TotalAmount = totalAmount;
            existing.Remarks = dto.Remarks;
            existing.UpdatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode());
            existing.UpdatedByUserId = _tenantService.GetCurrentUserId();
            existing.Entries = dto.Entries.Select(e => new PaymentVoucherEntry
            {
                PaymentVoucherId = id,
                LedgerId = e.LedgerId,
                Narration = e.Narration,
                Amount = e.Amount
            }).ToList();

            await _paymentVoucherRepository.UpdateAsync(existing);

            // Create new journal entry
            await CreateJournalEntryForUpdateAsync(id, existing.VoucherNo, dto, paymentLedgerId, totalAmount);

            return true;
        }

        private async Task CreateJournalEntryForUpdateAsync(int paymentVoucherId, string voucherNo, UpdatePaymentVoucherDto dto, int paymentLedgerId, decimal totalAmount)
        {
            // Get payment ledger name for narration
            var paymentLedger = await _db.Ledgers.FindAsync(paymentLedgerId);
            var paymentLedgerName = paymentLedger?.Title ?? dto.PaymentMethod;

            // Get expense ledger names for better narrations
            var entryLedgerIds = dto.Entries.Select(e => e.LedgerId).ToList();
            var ledgerNames = await _db.Ledgers
                .Where(l => entryLedgerIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.Title);

            var journalEntry = new JournalEntry
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                VoucherNo = voucherNo,
                VoucherDate = dto.VoucherDate,
                Description = dto.Remarks ?? "Payment Voucher",
                ReferenceType = "Payment",
                ReferenceId = paymentVoucherId,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Details = new List<JournalEntryDetail>()
            };

            // Entry ledgers based on transaction type (Debit or Credit)
            // Debit = cash paid out (Dr Entry, Cr Cash). Credit = cash received back (Dr Cash, Cr Entry).
            var isDebit = dto.TransactionType.Equals("Debit", StringComparison.OrdinalIgnoreCase);

            foreach (var entry in dto.Entries)
            {
                var expenseLedgerName = ledgerNames.GetValueOrDefault(entry.LedgerId, "Expense");
                var narration = $"Paid by {paymentLedgerName} to {expenseLedgerName}";

                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = entry.LedgerId,
                    DebitAmount = isDebit ? entry.Amount : 0,
                    CreditAmount = isDebit ? 0 : entry.Amount,
                    Narration = narration
                });
            }

            // Payment ledger entry (Cash/Bank/UPI)
            // Debit transaction → Cash credited (money going out). Credit → Cash debited (money coming in).
            var expenseNames = dto.Entries
                .Select(e => ledgerNames.GetValueOrDefault(e.LedgerId, "Expense"))
                .Distinct()
                .ToList();
            var creditNarration = expenseNames.Count == 1
                ? $"Paid by {paymentLedgerName} to {expenseNames[0]}"
                : $"Paid by {paymentLedgerName} to {string.Join(", ", expenseNames)}";

            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = paymentLedgerId,
                DebitAmount = isDebit ? 0 : totalAmount,
                CreditAmount = isDebit ? totalAmount : 0,
                Narration = creditNarration
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _paymentVoucherRepository.GetByIdAsync(id);
            if (existing == null)
                return false;

            // Delete journal entries for this payment voucher
            var journalEntry = await _db.JournalEntries
                .Include(je => je.Details)
                .FirstOrDefaultAsync(je => je.ReferenceType == "Payment" && je.ReferenceId == id);

            if (journalEntry != null)
            {
                _db.JournalEntryDetails.RemoveRange(journalEntry.Details);
                _db.JournalEntries.Remove(journalEntry);
                await _db.SaveChangesAsync();
            }

            await _paymentVoucherRepository.DeleteAsync(id);
            return true;
        }

        private static string GenerateNextVoucherNo(string? lastVoucherNo)
        {
            if (string.IsNullOrWhiteSpace(lastVoucherNo))
                return "PV-0001";

            // Extract numeric part (e.g., "PV-0085" -> 85)
            var numericPart = new string(lastVoucherNo.Where(char.IsDigit).ToArray());

            if (int.TryParse(numericPart, out int lastNumber))
            {
                return $"PV-{(lastNumber + 1):D4}";
            }

            return "PV-0001";
        }

        private static PaymentVoucherDto MapToDto(PaymentVoucher voucher)
        {
            return new PaymentVoucherDto
            {
                PaymentVoucherId = voucher.PaymentVoucherId,
                BranchId = voucher.BranchId,
                BranchName = voucher.Branch?.BranchName ?? string.Empty,
                VoucherNo = voucher.VoucherNo,
                VoucherDate = voucher.VoucherDate,
                PaymentMethod = voucher.PaymentMethod,
                TransactionType = voucher.TransactionType,
                PaymentLedgerId = voucher.PaymentLedgerId,
                PaymentLedgerName = voucher.PaymentLedger?.Title ?? string.Empty,
                TotalAmount = voucher.TotalAmount,
                Remarks = voucher.Remarks,
                CreatedDate = voucher.CreatedDate,
                Entries = voucher.Entries.Select(e => new PaymentVoucherEntryDto
                {
                    PaymentVoucherEntryId = e.PaymentVoucherEntryId,
                    LedgerId = e.LedgerId,
                    LedgerName = e.Ledger?.Title ?? string.Empty,
                    Narration = e.Narration,
                    Amount = e.Amount
                }).ToList()
            };
        }
    }
}
