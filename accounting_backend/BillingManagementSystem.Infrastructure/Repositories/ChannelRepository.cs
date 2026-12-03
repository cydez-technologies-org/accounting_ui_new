using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ChannelRepository : IChannelRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ChannelRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Channel>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.Channels
                .Where(c => c.StoreId == storeId)
                .OrderBy(c => c.ChannelName)
                .ToListAsync();
        }

        public async Task<Channel?> GetByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.Channels
                .FirstOrDefaultAsync(c => c.Id == id && c.StoreId == storeId);
        }

        public async Task<Channel?> GetByNameAsync(string channelName)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.Channels
                .FirstOrDefaultAsync(c => c.ChannelName == channelName && c.StoreId == storeId);
        }

        public async Task AddAsync(Channel channel)
        {
            _context.Channels.Add(channel);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Channel channel)
        {
            _context.Channels.Update(channel);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await _context.Channels.FindAsync(id);
            if (entity != null)
            {
                _context.Channels.Remove(entity);
                await _context.SaveChangesAsync();
            }
        }
    }
}
