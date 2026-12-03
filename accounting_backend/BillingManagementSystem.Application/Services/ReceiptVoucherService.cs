using BillingManagementSystem.Application.Dtos.ReceiptVoucher;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class ReceiptVoucherService : IReceiptVoucherService
    {
        private readonly IReceiptVoucherRepository _receiptVoucherRepository;
        private readonly IBranchRepository _branchRepository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;

        public ReceiptVoucherService(
            IReceiptVoucherRepository receiptVoucherRepository,
            IBranchRepository branchRepository,
            ITenantService tenantService,
            ApplicationDbContext db)
        {
            _receiptVoucherRepository = receiptVoucherRepository;
            _branchRepository = branchRepository;
            _tenantService = tenantService;
            _db = db;
        }

        public async Task<IEnumerable<ReceiptVoucherDto>> GetAllAsync()
        {
            var vouchers = await _receiptVoucherRepository.GetAllAsync();
            return vouchers.Select(MapToDto);
        }

        public async Task<ReceiptVoucherDto?> GetByIdAsync(int id)
        {
            var voucher = await _receiptVoucherRepository.GetByIdAsync(id);
            return voucher == null ? null : MapToDto(voucher);
        }

        public async Task<IEnumerable<ReceiptVoucherDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            var vouchers = await _receiptVoucherRepository.GetByDateRangeAsync(startDate, endDate);
            return vouchers.Select(MapToDto);
        }

        public async Task<ReceiptVoucherDto> CreateAsync(CreateReceiptVoucherDto dto)
        {
            // Validate branch
            var branch = await _branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            // Find or create payment ledger based on PaymentMethod (Cash, Bank, UPI) for this branch
            var storeId = _tenantService.GetCurrentStoreId();
            string baseLedgerTitle = dto.PaymentMethod.ToLower() switch
            {
                "cash" => "Cash",
                "bank" => "Bank Account",
                "upi" => "UPI",
                _ => dto.PaymentMethod
            };
            var expectedTitle = $"{baseLedgerTitle} - {branch.BranchName}";
            var paymentLedger = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.BranchId == dto.BranchId && (l.Title == expectedTitle || l.Title == baseLedgerTitle))
                .FirstOrDefaultAsync();

            if (paymentLedger == null)
            {
                // Auto-create the payment ledger for this branch
                paymentLedger = await CreatePaymentLedgerAsync(dto.PaymentMethod, storeId, dto.BranchId, branch.BranchName);
            }

            var paymentLedgerId = paymentLedger.Id;

            // Generate voucher number
            var lastVoucherNo = await _receiptVoucherRepository.GetLastVoucherNoAsync();
            var voucherNo = GenerateNextVoucherNo(lastVoucherNo);

            // Calculate total amount
            var totalAmount = dto.Entries.Sum(e => e.Amount);

            var receiptVoucher = new ReceiptVoucher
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
                Entries = dto.Entries.Select(e => new ReceiptVoucherEntry
                {
                    LedgerId = e.LedgerId,
                    Narration = e.Narration,
                    Amount = e.Amount
                }).ToList()
            };

            var id = await _receiptVoucherRepository.AddAsync(receiptVoucher);

            // Create Journal Entry for the receipt voucher
            await CreateJournalEntryAsync(id, voucherNo, dto, paymentLedgerId, totalAmount);

            var created = await _receiptVoucherRepository.GetByIdAsync(id);
            return MapToDto(created!);
        }

        private async Task CreateJournalEntryAsync(int receiptVoucherId, string voucherNo, CreateReceiptVoucherDto dto, int paymentLedgerId, decimal totalAmount)
        {
            // Get payment ledger name for narration
            var paymentLedger = await _db.Ledgers.FindAsync(paymentLedgerId);
            var paymentLedgerName = paymentLedger?.Title ?? dto.PaymentMethod;

            // Get income ledger names for better narrations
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
                Description = dto.Remarks ?? "Receipt Voucher",
                ReferenceType = "Receipt",
                ReferenceId = receiptVoucherId,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Details = new List<JournalEntryDetail>()
            };

            // Entry ledgers based on transaction type (Debit or Credit)
            // Credit = customer pays back (Dr Cash, Cr Customer). Debit = refund (Dr Customer, Cr Cash).
            var isDebit = dto.TransactionType.Equals("Debit", StringComparison.OrdinalIgnoreCase);

            foreach (var entry in dto.Entries)
            {
                var entryLedgerName = ledgerNames.GetValueOrDefault(entry.LedgerId, "Ledger");
                var narration = $"Received in {paymentLedgerName} from {entryLedgerName}";

                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = entry.LedgerId,
                    DebitAmount = isDebit ? entry.Amount : 0,
                    CreditAmount = isDebit ? 0 : entry.Amount,
                    Narration = narration
                });
            }

            // Payment ledger entry (Cash/Bank/UPI)
            // Credit transaction → Cash debited (money received). Debit → Cash credited (refund).
            var ledgerNames2 = dto.Entries
                .Select(e => ledgerNames.GetValueOrDefault(e.LedgerId, "Ledger"))
                .Distinct()
                .ToList();
            var paymentNarration = ledgerNames2.Count == 1
                ? $"Received in {paymentLedgerName} from {ledgerNames2[0]}"
                : $"Received in {paymentLedgerName} from {string.Join(", ", ledgerNames2)}";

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

        public async Task<bool> UpdateAsync(int id, UpdateReceiptVoucherDto dto)
        {
            var existing = await _receiptVoucherRepository.GetByIdAsync(id);
            if (existing == null)
                return false;

            // Validate branch
            var branch = await _branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            // Find or create payment ledger based on PaymentMethod (Cash, Bank, UPI) for this branch
            var storeId = _tenantService.GetCurrentStoreId();
            string baseLedgerTitle = dto.PaymentMethod.ToLower() switch
            {
                "cash" => "Cash",
                "bank" => "Bank Account",
                "upi" => "UPI",
                _ => dto.PaymentMethod
            };
            var expectedTitle = $"{baseLedgerTitle} - {branch.BranchName}";
            var paymentLedger = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.BranchId == dto.BranchId && (l.Title == expectedTitle || l.Title == baseLedgerTitle))
                .FirstOrDefaultAsync();

            if (paymentLedger == null)
            {
                // Auto-create the payment ledger for this branch
                paymentLedger = await CreatePaymentLedgerAsync(dto.PaymentMethod, storeId, dto.BranchId, branch.BranchName);
            }

            var paymentLedgerId = paymentLedger.Id;

            // Calculate total amount
            var totalAmount = dto.Entries.Sum(e => e.Amount);

            // Delete existing journal entries for this receipt voucher
            var existingJournalEntry = await _db.JournalEntries
                .Include(je => je.Details)
                .FirstOrDefaultAsync(je => je.ReferenceType == "Receipt" && je.ReferenceId == id);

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
            existing.Entries = dto.Entries.Select(e => new ReceiptVoucherEntry
            {
                ReceiptVoucherId = id,
                LedgerId = e.LedgerId,
                Narration = e.Narration,
                Amount = e.Amount
            }).ToList();

            await _receiptVoucherRepository.UpdateAsync(existing);

            // Create new journal entry
            await CreateJournalEntryForUpdateAsync(id, existing.VoucherNo, dto, paymentLedgerId, totalAmount);

            return true;
        }

        private async Task CreateJournalEntryForUpdateAsync(int receiptVoucherId, string voucherNo, UpdateReceiptVoucherDto dto, int paymentLedgerId, decimal totalAmount)
        {
            // Get payment ledger name for narration
            var paymentLedger = await _db.Ledgers.FindAsync(paymentLedgerId);
            var paymentLedgerName = paymentLedger?.Title ?? dto.PaymentMethod;

            // Get income ledger names for better narrations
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
                Description = dto.Remarks ?? "Receipt Voucher",
                ReferenceType = "Receipt",
                ReferenceId = receiptVoucherId,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Details = new List<JournalEntryDetail>()
            };

            // Entry ledgers based on transaction type (Debit or Credit)
            var isDebit = dto.TransactionType.Equals("Debit", StringComparison.OrdinalIgnoreCase);

            foreach (var entry in dto.Entries)
            {
                var entryLedgerName = ledgerNames.GetValueOrDefault(entry.LedgerId, "Ledger");
                var narration = $"Received in {paymentLedgerName} from {entryLedgerName}";

                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = entry.LedgerId,
                    DebitAmount = isDebit ? entry.Amount : 0,
                    CreditAmount = isDebit ? 0 : entry.Amount,
                    Narration = narration
                });
            }

            // Payment ledger entry (Cash/Bank/UPI)
            var ledgerNames2 = dto.Entries
                .Select(e => ledgerNames.GetValueOrDefault(e.LedgerId, "Ledger"))
                .Distinct()
                .ToList();
            var paymentNarration = ledgerNames2.Count == 1
                ? $"Received in {paymentLedgerName} from {ledgerNames2[0]}"
                : $"Received in {paymentLedgerName} from {string.Join(", ", ledgerNames2)}";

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

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _receiptVoucherRepository.GetByIdAsync(id);
            if (existing == null)
                return false;

            // Delete journal entries for this receipt voucher
            var journalEntry = await _db.JournalEntries
                .Include(je => je.Details)
                .FirstOrDefaultAsync(je => je.ReferenceType == "Receipt" && je.ReferenceId == id);

            if (journalEntry != null)
            {
                _db.JournalEntryDetails.RemoveRange(journalEntry.Details);
                _db.JournalEntries.Remove(journalEntry);
                await _db.SaveChangesAsync();
            }

            await _receiptVoucherRepository.DeleteAsync(id);
            return true;
        }

        private async Task<Ledger> CreatePaymentLedgerAsync(string paymentMethod, int? storeId, int branchId, string branchName)
        {
            // Determine the appropriate ledger title and account group
            // Include branch name in title for branch-specific ledgers
            string baseLedgerTitle;
            string accountGroupName;

            switch (paymentMethod.ToLower())
            {
                case "cash":
                    baseLedgerTitle = "Cash";
                    accountGroupName = "Cash-in-hand";
                    break;
                case "bank":
                    baseLedgerTitle = "Bank Account";
                    accountGroupName = "Bank Accounts";
                    break;
                case "upi":
                    baseLedgerTitle = "UPI";
                    accountGroupName = "Bank Accounts";
                    break;
                default:
                    baseLedgerTitle = paymentMethod;
                    accountGroupName = "Cash-in-hand";
                    break;
            }

            // Create branch-specific ledger title: "Cash - Branch Name"
            var ledgerTitle = $"{baseLedgerTitle} - {branchName}";

            // Find or create the account group
            var accountGroup = await _db.AccountGroups
                .Where(ag => (ag.StoreId == storeId || ag.StoreId == null) && ag.GroupName.ToLower() == accountGroupName.ToLower())
                .FirstOrDefaultAsync();

            if (accountGroup == null)
            {
                // Create the account group
                accountGroup = new AccountGroup
                {
                    StoreId = storeId,
                    GroupCode = accountGroupName.Replace(" ", "-").ToUpper(),
                    GroupName = accountGroupName,
                    BaseGroupId = 1,
                    Category = Domain.Enums.AccountGroupCategory.Asset,
                    CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.AccountGroups.Add(accountGroup);
                await _db.SaveChangesAsync();
            }

            // Generate ledger code
            var maxLedgerId = await _db.Ledgers
                .Where(l => l.StoreId == storeId)
                .MaxAsync(l => (int?)l.Id) ?? 0;

            var ledgerCode = $"L{(maxLedgerId + 1):D4}";

            // Create the ledger with branchId
            var newLedger = new Ledger
            {
                StoreId = storeId,
                BranchId = branchId,
                LedgerCode = ledgerCode,
                Title = ledgerTitle,
                AccountGroupId = accountGroup.Id
            };

            _db.Ledgers.Add(newLedger);
            await _db.SaveChangesAsync();

            return newLedger;
        }

        private static string GenerateNextVoucherNo(string? lastVoucherNo)
        {
            if (string.IsNullOrWhiteSpace(lastVoucherNo))
                return "RV-0001";

            // Extract numeric part (e.g., "RV-0085" -> 85)
            var numericPart = new string(lastVoucherNo.Where(char.IsDigit).ToArray());

            if (int.TryParse(numericPart, out int lastNumber))
            {
                return $"RV-{(lastNumber + 1):D4}";
            }

            return "RV-0001";
        }

        private static ReceiptVoucherDto MapToDto(ReceiptVoucher voucher)
        {
            return new ReceiptVoucherDto
            {
                ReceiptVoucherId = voucher.ReceiptVoucherId,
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
                Entries = voucher.Entries.Select(e => new ReceiptVoucherEntryDto
                {
                    ReceiptVoucherEntryId = e.ReceiptVoucherEntryId,
                    LedgerId = e.LedgerId,
                    LedgerName = e.Ledger?.Title ?? string.Empty,
                    Narration = e.Narration,
                    Amount = e.Amount
                }).ToList()
            };
        }
    }
}
