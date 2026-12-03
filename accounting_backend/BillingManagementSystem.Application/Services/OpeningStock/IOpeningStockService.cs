using BillingManagementSystem.Application.Dtos.OpeningStock;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.OpeningStock
{
    public interface IOpeningStockService
    {
        Task<List<OpeningStockDto>> GetOpeningStockListAsync(int? storeId, int? branchId);
        Task ImportOpeningStockAsync(byte[] fileBytes, string fileName, int? storeId, int? branchId);
        Task SaveOpeningStockAsync(SaveOpeningStockRequest request, int? storeId, int? branchId);
        Task<bool> GetOpeningStockStatusAsync(int? storeId, int? branchId);
        Task AdjustOpeningStockAsync(SaveOpeningStockRequest request, int? storeId, int? branchId);
        Task<byte[]> ExportTemplateAsync(int? storeId, int? branchId);
    }
}