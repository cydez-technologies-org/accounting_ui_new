using BillingManagementSystem.Application.Dtos.Channel;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class ChannelService : IChannelService
    {
        private readonly IChannelRepository _repository;
        private readonly ITenantService _tenantService;

        public ChannelService(IChannelRepository repository, ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ChannelDto>> GetAllAsync()
        {
            var list = await _repository.GetAllAsync();
            return list.Select(c => new ChannelDto { Id = c.Id, ChannelName = c.ChannelName });
        }

        public async Task<ChannelDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return null;
            return new ChannelDto { Id = entity.Id, ChannelName = entity.ChannelName };
        }

        public async Task<ChannelDto> CreateAsync(CreateChannelDto dto)
        {
            var existing = await _repository.GetByNameAsync(dto.ChannelName);
            if (existing != null)
                throw new ArgumentException($"Channel '{dto.ChannelName}' already exists.");

            var entity = new Channel
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                ChannelName = dto.ChannelName
            };

            await _repository.AddAsync(entity);
            return new ChannelDto { Id = entity.Id, ChannelName = entity.ChannelName };
        }

        public async Task<bool> UpdateAsync(int id, UpdateChannelDto dto)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            var existing = await _repository.GetByNameAsync(dto.ChannelName);
            if (existing != null && existing.Id != id)
                throw new ArgumentException($"Channel '{dto.ChannelName}' already exists.");

            entity.ChannelName = dto.ChannelName;
            await _repository.UpdateAsync(entity);
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            await _repository.DeleteAsync(id);
            return true;
        }
    }
}
