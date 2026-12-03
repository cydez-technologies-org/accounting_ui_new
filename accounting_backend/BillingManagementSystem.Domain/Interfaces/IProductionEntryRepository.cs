using System.Collections.Generic;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IProductionEntryRepository
    {
        Task<(IEnumerable<ProductionEntry> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null);
        Task<ProductionEntry?> GetByIdAsync(int id);
        Task AddAsync(ProductionEntry entry);
        Task UpdateAsync(ProductionEntry entry);
        Task DeleteAsync(ProductionEntry entry);
    }
}
