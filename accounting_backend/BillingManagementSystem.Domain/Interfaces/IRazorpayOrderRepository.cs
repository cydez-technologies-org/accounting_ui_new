using BillingManagementSystem.Domain.Models;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IRazorpayOrderRepository
    {
        Task<RazorpayOrder> AddAsync(RazorpayOrder order);
        Task<RazorpayOrder?> GetByRazorpayOrderIdAsync(string razorpayOrderId);
        Task UpdateAsync(RazorpayOrder order);
    }
}
