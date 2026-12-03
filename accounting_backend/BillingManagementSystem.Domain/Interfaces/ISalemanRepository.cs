using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ISalesmanRepository
    {
        Task<IEnumerable<Salesman>> GetAllAsync();
        Task<Salesman?> GetByIdAsync(int id);
        Task<Salesman?> GetBySalesmanIdAsync(string salesmanId);
        Task AddAsync(Salesman salesman);
        Task UpdateAsync(Salesman salesman);
        Task DeleteAsync(int id);
    }
}
