using BillingManagementSystem.Application.Dtos.JournalEntry;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class JournalEntryService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public JournalEntryService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<JournalEntry> CreateJournalEntryAsync(CreateJournalEntryDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            // Generate voucher number
            var voucherNo = await GenerateVoucherNoAsync(storeId, branchId);

            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = dto.VoucherDate,
                Description = dto.Description,
                ReferenceType = dto.ReferenceType,
                ReferenceId = dto.ReferenceId,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            // Add details
            foreach (var detailDto in dto.Details)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = detailDto.LedgerId,
                    DebitAmount = detailDto.DebitAmount,
                    CreditAmount = detailDto.CreditAmount,
                    Narration = detailDto.Narration
                });
            }

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
            return journalEntry;
        }

        private async Task<string> GenerateVoucherNoAsync(int? storeId, int? branchId)
        {
            var lastEntry = await _db.JournalEntries
                .Where(j => j.StoreId == storeId && j.BranchId == branchId)
                .OrderByDescending(j => j.Id)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastEntry != null && !string.IsNullOrEmpty(lastEntry.VoucherNo))
            {
                var parts = lastEntry.VoucherNo.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int lastNumber))
                {
                    nextNumber = lastNumber + 1;
                }
            }

            return $"JV-{nextNumber:D6}";
        }

        public async Task<List<JournalEntryDto>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var entries = await _db.JournalEntries
                .Where(j => j.StoreId == storeId && j.BranchId == branchId)
                .Include(j => j.Details)
                    .ThenInclude(d => d.Ledger)
                .OrderByDescending(j => j.VoucherDate)
                .ToListAsync();

            return entries.Select(j => new JournalEntryDto
            {
                Id = j.Id,
                VoucherNo = j.VoucherNo,
                VoucherDate = j.VoucherDate,
                Description = j.Description,
                ReferenceType = j.ReferenceType,
                ReferenceId = j.ReferenceId,
                Details = j.Details.Select(d => new JournalEntryDetailDto
                {
                    LedgerId = d.LedgerId,
                    LedgerName = d.Ledger?.Title ?? "",
                    DebitAmount = d.DebitAmount,
                    CreditAmount = d.CreditAmount,
                    Narration = d.Narration
                }).ToList()
            }).ToList();
        }
    }
}
