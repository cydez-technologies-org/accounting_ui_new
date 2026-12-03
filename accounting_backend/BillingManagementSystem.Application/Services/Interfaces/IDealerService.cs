using BillingManagementSystem.Application.Dtos.Dealer;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IDealerService
    {
        Task<IEnumerable<DealerDto>> GetAllAsync();
        Task<DealerDto?> GetByIdAsync(int id);
        Task<IEnumerable<DealerDto>> GetByDistributorIdAsync(int distributorId);
        Task<DealerDto> CreateAsync(CreateDealerDto dto);
        Task<DealerDto> UpdateAsync(int id, UpdateDealerDto dto);
        Task DeleteAsync(int id);
    }
}
