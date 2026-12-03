using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IBOMRepository
    {
        Task<(IEnumerable<BOM> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null);
        Task<BOM?> GetByIdAsync(int id);
        Task<BOM?> GetByItemAsync(int itemId, int? variantId);
        Task AddAsync(BOM bom);
        Task UpdateAsync(BOM bom);
        Task DeleteAsync(BOM bom);
    }
}
