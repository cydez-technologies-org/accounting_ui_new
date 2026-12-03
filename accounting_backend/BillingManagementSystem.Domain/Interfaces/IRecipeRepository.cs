using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IRecipeRepository
    {
        Task<Recipe?> GetByItemIdAsync(int itemId, int? variantId = null);
        Task<Recipe?> GetByIdAsync(int id);
        Task<IEnumerable<Recipe>> GetAllAsync(int? branchId = null);
        Task<IEnumerable<Recipe>> GetByItemIdAllVariantsAsync(int itemId);
        Task AddAsync(Recipe recipe);
        Task UpdateAsync(Recipe recipe);
        Task DeleteAsync(Recipe recipe);
    }
}
