using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IPurchaseOrderRepository
    {
        Task<PurchaseOrderHeader> AddAsync(PurchaseOrderHeader order);
        Task<PurchaseOrderHeader> UpdateAsync(PurchaseOrderHeader order);
        Task DeleteAsync(PurchaseOrderHeader order);
        Task<IEnumerable<PurchaseOrderHeader>> GetAllAsync();
        Task<(IEnumerable<PurchaseOrderHeader> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null);
        Task<(IEnumerable<PurchaseOrderHeader> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? orderNumber = null, DateTime? orderDate = null);
        Task<PurchaseOrderHeader?> GetByIdAsync(int id);
        Task<bool> DeletePurchaseOrderItemAsync(int purchaseOrderItemId);
    }
}
