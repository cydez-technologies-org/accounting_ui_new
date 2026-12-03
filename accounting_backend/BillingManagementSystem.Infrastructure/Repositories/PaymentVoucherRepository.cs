using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class PaymentVoucherRepository : IPaymentVoucherRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PaymentVoucherRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<PaymentVoucher>> GetAllAsync()
        {
            return await _context.PaymentVouchers
                .FilterByTenant(_tenantService)
                .Include(p => p.Branch)
                .Include(p => p.PaymentLedger)
                .Include(p => p.Entries)
                    .ThenInclude(e => e.Ledger)
                .Include(p => p.CreatedByUser)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<PaymentVoucher?> GetByIdAsync(int id)
        {
            return await _context.PaymentVouchers
                .FilterByTenant(_tenantService)
                .Include(p => p.Branch)
                .Include(p => p.PaymentLedger)
                .Include(p => p.Entries)
                    .ThenInclude(e => e.Ledger)
                .Include(p => p.CreatedByUser)
                .FirstOrDefaultAsync(p => p.PaymentVoucherId == id);
        }

        public async Task<IEnumerable<PaymentVoucher>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            return await _context.PaymentVouchers
                .FilterByTenant(_tenantService)
                .Include(p => p.Branch)
                .Include(p => p.PaymentLedger)
                .Include(p => p.Entries)
                    .ThenInclude(e => e.Ledger)
                .Include(p => p.CreatedByUser)
                .Where(p => p.VoucherDate >= startDate && p.VoucherDate <= endDate)
                .OrderByDescending(p => p.VoucherDate)
                .ToListAsync();
        }

        public async Task<string?> GetLastVoucherNoAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.PaymentVouchers
                .Where(p => p.StoreId == storeId)
                .OrderByDescending(p => p.PaymentVoucherId)
                .Select(p => p.VoucherNo)
                .FirstOrDefaultAsync();
        }

        public async Task<int> AddAsync(PaymentVoucher paymentVoucher)
        {
            _context.PaymentVouchers.Add(paymentVoucher);
            await _context.SaveChangesAsync();
            return paymentVoucher.PaymentVoucherId;
        }

        public async Task UpdateAsync(PaymentVoucher paymentVoucher)
        {
            // Remove existing entries
            var existingEntries = await _context.PaymentVoucherEntries
                .Where(e => e.PaymentVoucherId == paymentVoucher.PaymentVoucherId)
                .ToListAsync();
            _context.PaymentVoucherEntries.RemoveRange(existingEntries);

            _context.PaymentVouchers.Update(paymentVoucher);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var paymentVoucher = await _context.PaymentVouchers
                .Include(p => p.Entries)
                .FirstOrDefaultAsync(p => p.PaymentVoucherId == id);

            if (paymentVoucher != null)
            {
                _context.PaymentVoucherEntries.RemoveRange(paymentVoucher.Entries);
                _context.PaymentVouchers.Remove(paymentVoucher);
                await _context.SaveChangesAsync();
            }
        }
    }
}
