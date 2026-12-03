using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ILedgerRepository
    {
        Task<IEnumerable<Ledger>> GetAllAsync();
        Task<Ledger?> GetByIdAsync(int id);
        Task AddAsync(Ledger ledger);
        Task UpdateAsync(Ledger ledger);
        Task DeleteAsync(int id);
    }
}
