using BillingManagementSystem.Application.Dtos.Store;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IStoreService
    {
        Task<IEnumerable<StoreDto>> GetAllAsync();
        Task<StoreDto?> GetByIdAsync(int id);
        Task<StoreDto> CreateAsync(CreateStoreDto dto);
        Task<StoreWithBranchesResponseDto> CreateWithBranchesAsync(CreateStoreWithBranchesDto dto);
        Task<bool> UpdateAsync(int id, UpdateStoreDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
