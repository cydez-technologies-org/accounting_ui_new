using BillingManagementSystem.Application.Dtos.CustomerArea;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class CustomerAreaService : ICustomerAreaService
    {
        private readonly ICustomerAreaRepository _repository;
        private readonly ITenantService _tenantService;

        public CustomerAreaService(ICustomerAreaRepository repository, ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<CustomerAreaDto>> GetAllAsync()
        {
            var list = await _repository.GetAllAsync();
            return list.Select(a => new CustomerAreaDto { Id = a.Id, AreaName = a.AreaName });
        }

        public async Task<CustomerAreaDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return null;
            return new CustomerAreaDto { Id = entity.Id, AreaName = entity.AreaName };
        }

        public async Task<CustomerAreaDto> CreateAsync(CreateCustomerAreaDto dto)
        {
            var existing = await _repository.GetByNameAsync(dto.AreaName);
            if (existing != null)
                throw new ArgumentException($"Customer area '{dto.AreaName}' already exists.");

            var entity = new CustomerArea
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                AreaName = dto.AreaName
            };

            await _repository.AddAsync(entity);
            return new CustomerAreaDto { Id = entity.Id, AreaName = entity.AreaName };
        }

        public async Task<bool> UpdateAsync(int id, UpdateCustomerAreaDto dto)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            var existing = await _repository.GetByNameAsync(dto.AreaName);
            if (existing != null && existing.Id != id)
                throw new ArgumentException($"Customer area '{dto.AreaName}' already exists.");

            entity.AreaName = dto.AreaName;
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
