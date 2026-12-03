using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.PurchaseReturn;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPurchaseReturnService
    {
        Task<IEnumerable<PurchaseReturnDto>> GetAllAsync();
        Task<PaginatedResult<PurchaseReturnDto>> GetAllAsync(int page, int pageSize, string? search = null);
        Task<PaginatedResult<PurchaseReturnDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? returnNumber = null, DateTime? returnDate = null);
        Task<PurchaseReturnDto?> GetByIdAsync(int id);
        Task<PurchaseReturnDto?> GetByReturnNumberAsync(string returnNumber);
        Task<IEnumerable<PurchaseReturnDto>> GetByPurchaseIdAsync(int purchaseId);
        Task<IEnumerable<PurchaseReturnDto>> GetByVendorIdAsync(int vendorId);
        Task<IEnumerable<PurchaseReturnDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<PurchaseReturnDto> CreateAsync(CreatePurchaseReturnDto dto);
        Task<bool> UpdateAsync(int id, UpdatePurchaseReturnDto dto);
        Task<bool> DeleteAsync(int id);
        Task<bool> DeleteItemAsync(int returnId, int itemId);
        Task<bool> UpdateItemAsync(int returnId, int itemId, UpdatePurchaseReturnItemDto dto);
    }
}
