using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IManufacturerRepository
    {
        Task<IEnumerable<Manufacturer>> GetAllAsync();
        Task<Manufacturer> GetByIdAsync(int id);
        Task<Manufacturer> GetByCodeAsync(string code);
        Task<Manufacturer?> GetByNameAsync(string name);
        Task AddAsync(Manufacturer manufacturer);
        Task UpdateAsync(Manufacturer manufacturer);
        Task DeleteAsync(int id);
    }

}
