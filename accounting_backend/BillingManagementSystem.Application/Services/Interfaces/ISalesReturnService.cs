using BillingManagementSystem.Application.Dtos.SalesReturn;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ISalesReturnService
    {
        Task<IEnumerable<SalesReturnResponseDto>> GetAllAsync();
        Task<SalesReturnResponseDto?> GetByIdAsync(int id);
        Task<InvoiceDetailsDto?> GetInvoiceByBillNoAsync(string billNo);
        Task<SalesReturnResponseDto> CreateBulkAsync(CreateSalesReturnDto dto);
        Task<SalesReturnResponseDto> UpdateAsync(UpdateSalesReturnDto dto);
        Task DeleteAsync(int id);
    }
}
