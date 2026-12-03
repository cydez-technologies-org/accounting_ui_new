using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ISalesReturnRepository
    {
        Task<IEnumerable<SalesReturn>> GetAllAsync();
        Task<SalesReturn?> GetByIdAsync(int id);
        Task<SalesReturn?> GetByReturnNumberAsync(string returnNumber);
        Task AddAsync(SalesReturn salesReturn);
        Task UpdateAsync(SalesReturn salesReturn);
        Task DeleteAsync(int id);
    }
}
