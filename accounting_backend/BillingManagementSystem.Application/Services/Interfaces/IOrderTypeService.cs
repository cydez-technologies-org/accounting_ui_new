using BillingManagementSystem.Application.Dtos.OrderType;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IOrderTypeService
    {
        Task<IEnumerable<OrderTypeDto>> GetAllAsync();
        Task<OrderTypeDto?> GetByIdAsync(int id);
        Task<OrderTypeDto> CreateAsync(CreateOrderTypeDto dto);
        Task<bool> UpdateAsync(int id, UpdateOrderTypeDto dto);
        Task<bool> DeleteAsync(int id);
        Task SeedDefaultOrderTypesAsync();
    }
}
