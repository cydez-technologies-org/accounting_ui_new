using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IChannelRepository
    {
        Task<IEnumerable<Channel>> GetAllAsync();
        Task<Channel?> GetByIdAsync(int id);
        Task<Channel?> GetByNameAsync(string channelName);
        Task AddAsync(Channel channel);
        Task UpdateAsync(Channel channel);
        Task DeleteAsync(int id);
    }
}
