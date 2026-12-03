using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Quotation;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IQuotationService
    {
        Task<int> CreateQuotationAsync(CreateQuotationDto dto);
        Task<QuotationHeaderDto> UpdateQuotationAsync(UpdateQuotationDto dto);
        Task<QuotationHeaderDto> GetQuotationAsync(int id);
        Task<IEnumerable<QuotationHeaderDto>> GetQuotationsAsync();
        Task<PaginatedResult<QuotationHeaderDto>> GetQuotationsPaginatedAsync(int page, int pageSize, bool? isConverted, string? search, int? branchId, DateTime? fromDate, DateTime? toDate);
        Task DeleteQuotationAsync(int id);
        Task<bool> SendQuotationEmailAsync(int quotationId);
    }
}
