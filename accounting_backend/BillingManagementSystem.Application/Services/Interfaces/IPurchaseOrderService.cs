using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Purchase;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPurchaseOrderService
    {
        Task<PurchaseOrderHeaderDto> CreateAsync(CreatePurchaseOrderDto dto);
        Task<PurchaseOrderHeaderDto?> UpdateAsync(int id, UpdatePurchaseOrderDto dto);
        Task<bool> DeleteAsync(int id);
        Task<bool> DeleteItemAsync(int purchaseOrderItemId);
        Task<IEnumerable<PurchaseOrderHeaderDto>> GetAllAsync();
        Task<PaginatedResult<PurchaseOrderHeaderDto>> GetAllAsync(int page, int pageSize, string? search = null);
        Task<PaginatedResult<PurchaseOrderHeaderDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? orderNumber = null, DateTime? orderDate = null);
        Task<PurchaseOrderHeaderDto?> GetByIdAsync(int id);
        Task<PurchaseHeaderDto> ConvertToPurchaseAsync(int purchaseOrderId, CreatePurchaseOrderDto dto);
    }
}
