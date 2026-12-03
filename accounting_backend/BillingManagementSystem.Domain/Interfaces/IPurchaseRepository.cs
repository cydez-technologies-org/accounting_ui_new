using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IPurchaseRepository
    {
        Task<IEnumerable<PurchaseHeader>> GetAllAsync();
        Task<(IEnumerable<PurchaseHeader> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null, string? purchaseType = null);
        Task<(IEnumerable<PurchaseHeader> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? invoiceNumber = null, DateTime? invoiceDate = null);
        Task<PurchaseHeader?> GetByIdAsync(int id);
        Task<PurchaseHeader?> GetByInvoiceNumberAsync(string invoiceNumber);
        Task<IEnumerable<PurchaseHeader>> GetByVendorIdAsync(int vendorId);
        Task<IEnumerable<PurchaseHeader>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<string?> GetLastInvoiceNumberAsync(string prefix = "INV");
        Task<PurchaseItem?> GetPurchaseItemByIdAsync(int purchaseItemId);
        Task<int> AddAsync(PurchaseHeader purchase);
        Task UpdateAsync(PurchaseHeader purchase);
        Task DeleteAsync(int id);
        Task DeletePurchaseItemAsync(int purchaseItemId);
    }
}
