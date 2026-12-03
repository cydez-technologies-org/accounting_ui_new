using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ReceiptVoucherRepository : IReceiptVoucherRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ReceiptVoucherRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ReceiptVoucher>> GetAllAsync()
        {
            return await _context.ReceiptVouchers
                .FilterByTenant(_tenantService)
                .Include(r => r.Branch)
                .Include(r => r.PaymentLedger)
                .Include(r => r.Entries)
                    .ThenInclude(e => e.Ledger)
                .OrderByDescending(r => r.VoucherDate)
                .ThenByDescending(r => r.ReceiptVoucherId)
                .ToListAsync();
        }

        public async Task<ReceiptVoucher?> GetByIdAsync(int id)
        {
            return await _context.ReceiptVouchers
                .FilterByTenant(_tenantService)
                .Include(r => r.Branch)
                .Include(r => r.PaymentLedger)
                .Include(r => r.Entries)
                    .ThenInclude(e => e.Ledger)
                .FirstOrDefaultAsync(r => r.ReceiptVoucherId == id);
        }

        public async Task<IEnumerable<ReceiptVoucher>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            return await _context.ReceiptVouchers
                .FilterByTenant(_tenantService)
                .Include(r => r.Branch)
                .Include(r => r.PaymentLedger)
                .Include(r => r.Entries)
                    .ThenInclude(e => e.Ledger)
                .Where(r => r.VoucherDate >= startDate && r.VoucherDate <= endDate)
                .OrderByDescending(r => r.VoucherDate)
                .ThenByDescending(r => r.ReceiptVoucherId)
                .ToListAsync();
        }

        public async Task<string?> GetLastVoucherNoAsync()
        {
            return await _context.ReceiptVouchers
                .FilterByTenant(_tenantService)
                .OrderByDescending(r => r.ReceiptVoucherId)
                .Select(r => r.VoucherNo)
                .FirstOrDefaultAsync();
        }

        public async Task<int> AddAsync(ReceiptVoucher receiptVoucher)
        {
            _context.ReceiptVouchers.Add(receiptVoucher);
            await _context.SaveChangesAsync();
            return receiptVoucher.ReceiptVoucherId;
        }

        public async Task UpdateAsync(ReceiptVoucher receiptVoucher)
        {
            // Remove existing entries
            var existingEntries = await _context.ReceiptVoucherEntries
                .Where(e => e.ReceiptVoucherId == receiptVoucher.ReceiptVoucherId)
                .ToListAsync();

            _context.ReceiptVoucherEntries.RemoveRange(existingEntries);

            _context.ReceiptVouchers.Update(receiptVoucher);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var receiptVoucher = await _context.ReceiptVouchers
                .Include(r => r.Entries)
                .FirstOrDefaultAsync(r => r.ReceiptVoucherId == id);

            if (receiptVoucher != null)
            {
                _context.ReceiptVoucherEntries.RemoveRange(receiptVoucher.Entries);
                _context.ReceiptVouchers.Remove(receiptVoucher);
                await _context.SaveChangesAsync();
            }
        }
    }
}
