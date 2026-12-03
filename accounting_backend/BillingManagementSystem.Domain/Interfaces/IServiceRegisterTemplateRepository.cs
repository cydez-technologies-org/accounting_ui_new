using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IServiceRegisterTemplateRepository
    {
        Task<IEnumerable<ServiceRegisterTemplate>> GetAllAsync();
        Task<ServiceRegisterTemplate?> GetByIdAsync(int id);
        Task AddAsync(ServiceRegisterTemplate template);
        Task UpdateAsync(ServiceRegisterTemplate template);
        Task DeleteAsync(int id);
        Task<bool> ExistsAsync(string templateName, int? excludeId = null);
    }
}
