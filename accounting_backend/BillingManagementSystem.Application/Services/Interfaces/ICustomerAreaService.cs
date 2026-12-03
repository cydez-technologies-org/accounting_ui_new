using BillingManagementSystem.Application.Dtos.CustomerArea;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ICustomerAreaService
    {
        Task<IEnumerable<CustomerAreaDto>> GetAllAsync();
        Task<CustomerAreaDto?> GetByIdAsync(int id);
        Task<CustomerAreaDto> CreateAsync(CreateCustomerAreaDto dto);
        Task<bool> UpdateAsync(int id, UpdateCustomerAreaDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
