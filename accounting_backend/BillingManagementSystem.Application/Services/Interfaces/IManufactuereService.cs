using BillingManagementSystem.Application.Dtos.Manufacturer;
using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IManufacturerService
    {
        Task<IEnumerable<ManufacturerDto>> GetAllAsync();
        Task<ManufacturerDto?> GetByIdAsync(int id);
        Task<ManufacturerDto> CreateAsync(CreateManufacturerDto manufacturer);
        Task<bool> UpdateAsync(int id, UpdateManufacturerDto manufacturer);
        Task<bool> DeleteAsync(int id);
    }
}
