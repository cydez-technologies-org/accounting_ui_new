using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ICustomerRepository
    {
        Task<IEnumerable<Customer>> GetAllAsync();
        Task<Customer?> GetByIdAsync(int id);
        Task<IEnumerable<Customer>> GetByCustomersIdAsync(string customersId);
        Task AddAsync(Customer item);
        Task UpdateAsync(Customer item);
        Task DeleteAsync(int id);
    }
}