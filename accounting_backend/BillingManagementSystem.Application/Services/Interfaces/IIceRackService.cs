using BillingManagementSystem.Application.Dtos.IceRack;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IIceRackService
    {
        Task<List<IceRackDto>> GetAllAsync(int? branchId);
        Task<IceRackDto?> GetByIdAsync(int rackId);
        Task<IceRackDto> CreateAsync(SaveIceRackDto dto);
        Task<IceRackDto?> UpdateAsync(int rackId, SaveIceRackDto dto);
        Task<bool> DeleteAsync(int rackId);
        Task<List<IceProductionDashboardDto>> GetDashboardAsync(int? branchId);
    }
}
