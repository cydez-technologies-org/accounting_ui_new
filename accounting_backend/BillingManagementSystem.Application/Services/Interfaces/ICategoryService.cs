using BillingManagementSystem.Application.Dtos.Category;
using BillingManagementSystem.Application.Dtos.Common;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ICategoryService
    {
        Task<IEnumerable<CategoryDto>> GetAllAsync();
        Task<IEnumerable<CategorySummaryDto>> GetCategorySummariesAsync(int? branchId = null, string? type = null);
        Task<PaginatedResult<CategoryItemDto>> GetItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, string? type = null, string? priceListName = null);
        Task<PaginatedResult<CategoryItemDto>> SearchItemsAsync(string search, int page, int pageSize, int? branchId = null, string? type = null, string? priceListName = null);
        Task<PaginatedResult<CategoryItemDto>> GetAllItemsAsync(int page, int pageSize, int? branchId = null);

        // KOT-specific methods (ItemClass == General only)
        Task<IEnumerable<CategorySummaryDto>> GetKotCategorySummariesAsync(int? branchId = null);
        Task<PaginatedResult<CategoryItemDto>> GetKotItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, int? orderTypeId = null);
        Task<PaginatedResult<CategoryItemDto>> SearchKotItemsAsync(string search, int page, int pageSize, int? branchId = null, int? orderTypeId = null);
        Task<PaginatedResult<CategoryItemDto>> GetAllKotItemsAsync(int page, int pageSize, int? branchId = null, int? orderTypeId = null);

        void InvalidateCache();
        Task<CategoryDto?> GetByIdAsync(int id);
        Task<CategoryDto> CreateAsync(CreateCategoryDto dto);
        Task<bool> UpdateAsync(int id, UpdateCategoryDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
