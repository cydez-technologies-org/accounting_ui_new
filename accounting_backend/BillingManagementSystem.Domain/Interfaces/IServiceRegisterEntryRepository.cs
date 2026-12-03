using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IServiceRegisterEntryRepository
    {
        Task<IEnumerable<ServiceRegisterEntry>> GetAllAsync(
            int? templateId = null,
            string? search = null,
            ServiceRegisterEntryStatus? status = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? customerId = null);
        Task<ServiceRegisterEntry?> GetByIdAsync(int id);
        Task AddAsync(ServiceRegisterEntry entry);
        Task UpdateAsync(ServiceRegisterEntry entry);
        Task UpdateStatusAsync(int id, ServiceRegisterEntryStatus status);
        Task DeleteAsync(int id);
    }
}
