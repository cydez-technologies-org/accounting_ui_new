using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IQuotationRepository
    {
        Task<QuotationHeader> AddAsync(QuotationHeader quotation);
        Task<QuotationHeader> UpdateAsync(QuotationHeader quotation);
        Task DeleteAsync(QuotationHeader quotation);
        Task<IEnumerable<QuotationHeader>> GetAllAsync();
        Task<(List<QuotationHeader> Items, int TotalCount)> GetPaginatedAsync(int page, int pageSize, bool? isConverted, string? search, int? branchId, DateTime? fromDate, DateTime? toDate);
        Task<QuotationHeader?> GetByIdAsync(int id);
        Task<string?> GetLastQuotationNumberAsync();
    }
}
