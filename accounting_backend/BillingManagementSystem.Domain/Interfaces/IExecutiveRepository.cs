using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IExecutiveRepository
    {
        Task<IEnumerable<Executive>> GetAllAsync();
        Task<IEnumerable<Executive>> GetByDealerIdAsync(int dealerId);
        Task<Executive?> GetByIdAsync(int id);
        Task AddAsync(Executive executive);
        Task UpdateAsync(Executive executive);
        Task DeleteAsync(int id);
    }
}
