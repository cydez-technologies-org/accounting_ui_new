using BillingManagementSystem.Application.Dtos.Branch;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IBranchService
    {
        Task<IEnumerable<BranchDto>> GetAllAsync();
        Task<BranchDto?> GetByIdAsync(int id);
        Task<IEnumerable<BranchDto>> GetByAdminIdAsync(string adminId);
        Task<BranchDto> CreateAsync(CreateBranchDto dto);
        Task<bool> UpdateAsync(int id, UpdateBranchDto dto);
        Task<IEnumerable<BranchDto>> UpdateMultipleAsync(UpdateMultipleBranchesDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
