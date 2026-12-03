using BillingManagementSystem.Application.Dtos.AccountGroup;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IAccountGroupService
    {
        Task<IEnumerable<AccountGroupDto>> GetAllAsync();
        Task<AccountGroupDto?> GetByIdAsync(int id);
        Task<AccountGroupDto> CreateAsync(CreateAccountGroupDto dto);
        Task<bool> UpdateAsync(int id, UpdateAccountGroupDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
