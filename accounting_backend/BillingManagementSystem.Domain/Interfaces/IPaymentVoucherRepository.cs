using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IPaymentVoucherRepository
    {
        Task<PaymentVoucher?> GetByIdAsync(int id);
        Task<IEnumerable<PaymentVoucher>> GetAllAsync();
        Task<IEnumerable<PaymentVoucher>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<string?> GetLastVoucherNoAsync();
        Task<int> AddAsync(PaymentVoucher paymentVoucher);
        Task UpdateAsync(PaymentVoucher paymentVoucher);
        Task DeleteAsync(int id);
    }
}
