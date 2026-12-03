using BillingManagementSystem.Application.Dtos.Printer;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPrinterService
    {
        Task<PrinterDto> SaveAsync(CreatePrinterDto dto);
        Task<IEnumerable<PrinterDto>> GetByBranchAsync(int branchId);
        Task<PrinterDto?> GetByIdAsync(int id);
        Task<bool> UpdateAsync(int id, UpdatePrinterDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
