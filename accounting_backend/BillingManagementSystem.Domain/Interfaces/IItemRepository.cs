using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IItemRepository
    {
        Task<IEnumerable<Item>> GetAllAsync();
        Task<(IEnumerable<Item> Items, int TotalCount)> GetAllPagedAsync(int page, int pageSize, string? search = null, int? branchId = null, int? categoryId = null, int? itemClass = null);
        Task<Item?> GetByIdAsync(int id);
        Task<IEnumerable<Item>> GetByCategoryIdAsync(int categoryId);
        Task<IEnumerable<Item>> GetByBranchIdAsync(int branchId);
        Task<Item?> GetByCodeAsync(string code);
        Task<Item?> GetByBarcodeAsync(string barcode);
        Task<bool> ExistsByNameAsync(string itemName);
        Task<bool> ExistsByNameInBranchAsync(string itemName, int branchId);
        Task<bool> ExistsByNameExcludingIdAsync(string itemName, int excludeId);
        Task<bool> ExistsByNameInBranchExcludingIdAsync(string itemName, int? branchId, int excludeId);
        Task<bool> ExistsByBarcodeInBranchExcludingIdAsync(string barcode, int? branchId, int excludeId);
        Task<bool> ExistsByCodeInBranchExcludingIdAsync(string itemCode, int? branchId, int excludeId);
        Task AddAsync(Item item);
        Task UpdateAsync(Item item);
        Task DeleteAsync(int id);
    }
}
