using BillingManagementSystem.Application.Dtos.Channel;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IChannelService
    {
        Task<IEnumerable<ChannelDto>> GetAllAsync();
        Task<ChannelDto?> GetByIdAsync(int id);
        Task<ChannelDto> CreateAsync(CreateChannelDto dto);
        Task<bool> UpdateAsync(int id, UpdateChannelDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
