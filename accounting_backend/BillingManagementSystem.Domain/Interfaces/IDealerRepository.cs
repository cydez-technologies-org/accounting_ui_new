using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IDealerRepository
    {
        Task<IEnumerable<Dealer>> GetAllAsync();
        Task<Dealer?> GetByIdAsync(int id);
        Task<IEnumerable<Dealer>> GetByDistributorIdAsync(int distributorId);
        Task AddAsync(Dealer dealer);
        Task UpdateAsync(Dealer dealer);
        Task DeleteAsync(int id);
        Task<bool> ExistsByEmailAsync(string email);
        Task<bool> ExistsByLicenseNumberAsync(string licenseNumber);
    }
}
