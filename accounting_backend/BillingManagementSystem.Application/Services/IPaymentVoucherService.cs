using BillingManagementSystem.Application.Dtos.PaymentVoucher;

namespace BillingManagementSystem.Application.Services
{
    public interface IPaymentVoucherService
    {
        Task<IEnumerable<PaymentVoucherDto>> GetAllAsync();
        Task<PaymentVoucherDto?> GetByIdAsync(int id);
        Task<IEnumerable<PaymentVoucherDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<PaymentVoucherDto> CreateAsync(CreatePaymentVoucherDto dto);
        Task<bool> UpdateAsync(int id, UpdatePaymentVoucherDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
