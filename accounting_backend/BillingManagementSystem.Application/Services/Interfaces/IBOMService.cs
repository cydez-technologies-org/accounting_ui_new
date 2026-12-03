using BillingManagementSystem.Application.Dtos.BOM;
using BillingManagementSystem.Application.Dtos.Common;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IBOMService
    {
        Task<PaginatedResult<BOMDto>> GetAllAsync(int page, int pageSize, string? search = null);
        Task<BOMDto?> GetByIdAsync(int id);
        Task<BOMDto?> GetByItemAsync(int itemId, int? variantId);
        Task<BOMDto> CreateAsync(CreateBOMDto dto);
        Task<BOMDto> UpdateAsync(int id, CreateBOMDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
