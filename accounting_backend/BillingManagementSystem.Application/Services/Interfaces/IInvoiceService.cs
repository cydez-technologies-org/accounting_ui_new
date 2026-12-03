using BillingManagementSystem.Application.Dtos.Invoice;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IInvoiceService
    {
        Task<IEnumerable<InvoiceDto>> GetAllAsync(int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null, string? paymentMethod = null, int? vendorId = null);
        Task<IEnumerable<InvoiceDto>> GetByCustomerIdAsync(int customerId, int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null, string? paymentMethod = null);
        Task<IEnumerable<InvoiceItemDto>> GetItemsByInvoiceIdAsync(int invoiceId);
    }
}
