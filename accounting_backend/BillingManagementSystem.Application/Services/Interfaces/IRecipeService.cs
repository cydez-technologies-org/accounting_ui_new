using BillingManagementSystem.Application.Dtos.Recipe;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IRecipeService
    {
        Task<RecipeDto?> GetByItemIdAsync(int itemId, int? variantId = null);
        Task<IEnumerable<RecipeDto>> GetByItemIdAllVariantsAsync(int itemId);
        Task<RecipeDto?> GetByIdAsync(int id);
        Task<IEnumerable<RecipeDto>> GetAllAsync(int? branchId = null);
        Task<RecipeDto> CreateAsync(CreateRecipeDto dto);
        Task<RecipeDto> UpdateAsync(int id, UpdateRecipeDto dto);
        Task DeleteAsync(int id);
        Task RecalculateCostsForRawItemAsync(int rawItemId);
    }
}
