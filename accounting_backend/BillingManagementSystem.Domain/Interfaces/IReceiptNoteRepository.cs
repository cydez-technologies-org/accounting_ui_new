using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IReceiptNoteRepository
    {
        Task AddAsync(ReceiptNote receiptNote);
        Task<IEnumerable<ReceiptNote>> GetAllAsync();
        Task<ReceiptNote?> GetByIdAsync(int id);
        Task UpdateAsync(ReceiptNote receiptNote);
        Task DeleteAsync(ReceiptNote receiptNote);
    }
}