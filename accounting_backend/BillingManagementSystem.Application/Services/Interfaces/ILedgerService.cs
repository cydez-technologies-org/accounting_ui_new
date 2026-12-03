using BillingManagementSystem.Application.Dtos.Ledger;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ILedgerService
    {
        Task<IEnumerable<LedgerDto>> GetAllAsync(int? branchId = null, string? search = null);
        Task<IEnumerable<LedgerDto>> GetByBranchIdAsync(int branchId);
        Task<IEnumerable<LedgerDto>> FilterAsync(int branchId, string? type);
        Task<LedgerDto?> GetByIdAsync(int id);
        Task<LedgerTransactionResponse> GetTransactionsAsync(int id, DateTime? fromDate, DateTime? toDate, string? saleType = null, string? userId = null);
        Task<LedgerDto> CreateAsync(CreateLedgerDto dto);
        Task<bool> UpdateAsync(int id, UpdateLedgerDto dto);
        Task<bool> DeleteAsync(int id);

        // Ensures the default per-branch "Employee" ledger (and its account group) exists.
        Task EnsureEmployeeLedgerAsync(int storeId, int branchId);
        Task EnsureAllEmployeeLedgersAsync();
    }
}
