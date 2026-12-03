using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Application.Dtos.Saleman;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ISalesmanService
    {
        Task<IEnumerable<SalesmanDto>> GetAllAsync();
        Task<SalesmanDto?> GetByIdAsync(int id);
        Task<SalesmanDto> CreateAsync(CreateSalesmanDto dto);
        Task<bool> UpdateAsync(int id, UpdateSalesmanDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
