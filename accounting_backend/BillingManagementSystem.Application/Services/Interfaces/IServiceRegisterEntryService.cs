using BillingManagementSystem.Application.Dtos.ServiceRegisterEntry;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IServiceRegisterEntryService
    {
        Task<IEnumerable<ServiceRegisterEntrySummaryDto>> GetAllAsync(
            int? templateId = null,
            string? search = null,
            string? status = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? customerId = null);
        Task<ServiceRegisterEntryDto?> GetByIdAsync(int id);
        Task<ServiceRegisterEntryDto> CreateAsync(CreateServiceRegisterEntryDto dto);
        Task<bool> UpdateAsync(int id, UpdateServiceRegisterEntryDto dto);
        Task<bool> UpdateStatusAsync(int id, PatchServiceRegisterEntryStatusDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
