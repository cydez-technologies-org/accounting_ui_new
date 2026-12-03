using BillingManagementSystem.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IPurchaseReturnRepository
    {
        Task<IEnumerable<PurchaseReturn>> GetAllAsync();
        Task<(IEnumerable<PurchaseReturn> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null);
        Task<(IEnumerable<PurchaseReturn> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? returnNumber = null, DateTime? returnDate = null);
        Task<PurchaseReturn?> GetByIdAsync(int id);
        Task<PurchaseReturn?> GetByReturnNumberAsync(string returnNumber);
        Task<IEnumerable<PurchaseReturn>> GetByPurchaseIdAsync(int purchaseId);
        Task<IEnumerable<PurchaseReturn>> GetByVendorIdAsync(int vendorId);
        Task<IEnumerable<PurchaseReturn>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<string?> GetLastReturnNumberAsync();
        Task<int> AddAsync(PurchaseReturn purchaseReturn);
        Task UpdateAsync(PurchaseReturn purchaseReturn);
        Task DeleteAsync(int id);
    }
}
