using BillingManagementSystem.Application.Dtos.Executive;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IExecutiveService
    {
        Task<IEnumerable<ExecutiveDto>> GetAllAsync();
        Task<IEnumerable<ExecutiveDto>> GetByDealerIdAsync(int dealerId);
        Task<ExecutiveDto?> GetByIdAsync(int id);
        Task<ExecutiveDto> CreateAsync(CreateExecutiveDto dto);
        Task<bool> UpdateAsync(int id, UpdateExecutiveDto dto, int? dealerGuardId);
        Task<bool> DeleteAsync(int id, int? dealerGuardId);
    }
}
