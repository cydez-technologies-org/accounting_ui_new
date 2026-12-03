using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ICustomerAreaRepository
    {
        Task<IEnumerable<CustomerArea>> GetAllAsync();
        Task<CustomerArea?> GetByIdAsync(int id);
        Task<CustomerArea?> GetByNameAsync(string areaName);
        Task AddAsync(CustomerArea customerArea);
        Task UpdateAsync(CustomerArea customerArea);
        Task DeleteAsync(int id);
    }
}
