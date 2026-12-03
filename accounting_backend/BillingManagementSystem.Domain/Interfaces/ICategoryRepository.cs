using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ICategoryRepository
    {
        Task<IEnumerable<Category>> GetAllAsync();
        Task<IEnumerable<(Category Category, int ItemCount)>> GetAllCategoriesWithCountAsync(int? branchId = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> GetItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, string? type = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> SearchItemsAsync(string search, int page, int pageSize, int? branchId = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> GetAllItemsAsync(int page, int pageSize, int? branchId = null);

        // KOT-specific methods (ItemClass == General only)
        Task<IEnumerable<(Category Category, int ItemCount)>> GetKotCategoriesWithCountAsync(int? branchId = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> GetKotItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> SearchKotItemsAsync(string search, int page, int pageSize, int? branchId = null);
        Task<(IEnumerable<Item> Items, int TotalCount)> GetAllKotItemsAsync(int page, int pageSize, int? branchId = null);

        Task<Category?> GetByIdAsync(int id);
        Task<Category?> GetByNameAsync(string categoryName);
        Task AddAsync(Category category);
        Task UpdateAsync(Category category);
        Task DeleteAsync(int id);
    }
}
