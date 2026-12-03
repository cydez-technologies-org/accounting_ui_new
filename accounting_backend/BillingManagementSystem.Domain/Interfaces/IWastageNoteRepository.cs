using BillingManagementSystem.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IDeliveryItemNoteRepository
    {
        Task AddAsync(DeliveryItemNote note);
        Task<IEnumerable<DeliveryItemNote>> GetAllAsync();
        Task<DeliveryItemNote?> GetByIdAsync(int id);
        Task UpdateAsync(DeliveryItemNote note);
        Task DeleteAsync(DeliveryItemNote note);
    }
}
