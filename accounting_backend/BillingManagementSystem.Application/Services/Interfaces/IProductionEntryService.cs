using System.Threading.Tasks;
using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.ProductionEntry;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IProductionEntryService
    {
        Task<PaginatedResult<ProductionEntryDto>> GetAllAsync(int page, int pageSize, string? search = null);
        Task<ProductionEntryDto?> GetByIdAsync(int id);
        Task<ProductionEntryDto> CreateAsync(CreateProductionEntryDto dto);
        Task<ProductionEntryDto> UpdateAsync(int id, CreateProductionEntryDto dto);
        Task<bool> DeleteAsync(int id);
        Task<string> GeneratePENumberAsync();
    }
}
