using BillingManagementSystem.Application.Dtos.SubRack;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ISubRackService
    {
        Task<List<SubRackDto>> GetAllAsync();
        Task<SubRackDto?> GetByIdAsync(int subRackId);
        Task<List<SubRackDto>> GetByRackIdAsync(int rackId);
        Task<SubRackDto?> CreateAsync(SaveSubRackDto dto);
        Task<SubRackDto?> UpdateAsync(int subRackId, SaveSubRackDto dto);
        Task<bool> DeleteAsync(int subRackId);
    }
}
