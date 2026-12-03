using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IModuleRepository
    {
        Task<IEnumerable<Module>> GetAllAsync();
        Task<Module?> GetByIdAsync(int id);
        Task<Module?> GetByNameAsync(string moduleName);
        Task<Module> AddAsync(Module module);
        Task UpdateAsync(Module module);
        Task DeleteAsync(int id);
        Task<IEnumerable<Module>> SearchAsync(string searchQuery);
    }
}
