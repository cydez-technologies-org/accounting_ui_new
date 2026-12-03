using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IReceiptVoucherRepository
    {
        Task<IEnumerable<ReceiptVoucher>> GetAllAsync();
        Task<ReceiptVoucher?> GetByIdAsync(int id);
        Task<IEnumerable<ReceiptVoucher>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<string?> GetLastVoucherNoAsync();
        Task<int> AddAsync(ReceiptVoucher receiptVoucher);
        Task UpdateAsync(ReceiptVoucher receiptVoucher);
        Task DeleteAsync(int id);
    }
}
