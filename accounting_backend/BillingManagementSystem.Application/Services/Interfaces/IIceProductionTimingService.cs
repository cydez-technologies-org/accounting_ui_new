using BillingManagementSystem.Application.Dtos.IceRack;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IIceProductionTimingService
    {
        Task<IceProductionTimingDto> GetAsync(int? branchId);
        Task<IceProductionTimingDto> SaveAsync(IceProductionTimingDto dto);
    }
}
