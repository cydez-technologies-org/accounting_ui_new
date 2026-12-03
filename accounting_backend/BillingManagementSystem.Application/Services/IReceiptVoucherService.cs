using BillingManagementSystem.Application.Dtos.ReceiptVoucher;

namespace BillingManagementSystem.Application.Services
{
    public interface IReceiptVoucherService
    {
        Task<IEnumerable<ReceiptVoucherDto>> GetAllAsync();
        Task<ReceiptVoucherDto?> GetByIdAsync(int id);
        Task<IEnumerable<ReceiptVoucherDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<ReceiptVoucherDto> CreateAsync(CreateReceiptVoucherDto dto);
        Task<bool> UpdateAsync(int id, UpdateReceiptVoucherDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
