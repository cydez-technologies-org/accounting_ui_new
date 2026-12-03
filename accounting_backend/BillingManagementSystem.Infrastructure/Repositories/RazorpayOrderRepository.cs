using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class RazorpayOrderRepository : IRazorpayOrderRepository
    {
        private readonly ApplicationDbContext _db;
        public RazorpayOrderRepository(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<RazorpayOrder> AddAsync(RazorpayOrder order)
        {
            _db.Add(order);
            await _db.SaveChangesAsync();
            return order;
        }

        public async Task<RazorpayOrder?> GetByRazorpayOrderIdAsync(string razorpayOrderId)
        {
            return await _db.Set<RazorpayOrder>().FirstOrDefaultAsync(x => x.RazorpayOrderId == razorpayOrderId);
        }

        public async Task UpdateAsync(RazorpayOrder order)
        {
            _db.Update(order);
            await _db.SaveChangesAsync();
        }
    }
}
