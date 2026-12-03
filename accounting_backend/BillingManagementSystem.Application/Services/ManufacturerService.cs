using BillingManagementSystem.Application.Dtos.Manufacturer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class ManufacturerService : IManufacturerService
    {
        private readonly IManufacturerRepository _repository;
        private readonly ITenantService _tenantService;

        public ManufacturerService(IManufacturerRepository repository, ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        public async Task<ManufacturerDto> CreateAsync(CreateManufacturerDto dto)
        {
            // Check for duplicate name
            var existingByName = await _repository.GetByNameAsync(dto.Name);
            if (existingByName != null)
                throw new InvalidOperationException("Manufacturer already exist");

            // Auto-generate Code
            string code = await GenerateCodeAsync();

            var entity = new Manufacturer
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                Code = code,
                Name = dto.Name,
                Email = dto.Email,
                Phone = dto.Phone
            };

            await _repository.AddAsync(entity);

            return new ManufacturerDto
            {
                Id = entity.Id,
                Code = entity.Code,
                Name = entity.Name,
                Email = entity.Email,
                Phone = entity.Phone
            };
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<ManufacturerDto>> GetAllAsync()
        {
            var list = await _repository.GetAllAsync();
            
            // If no manufacturers exist for this store, create a default one
            if (!list.Any())
            {
                var defaultManufacturer = new Manufacturer
                {
                    StoreId = _tenantService.GetCurrentStoreId(),
                    Code = "MFR01",
                    Name = "Default"
                };
                await _repository.AddAsync(defaultManufacturer);
                
                // Refresh the list
                list = await _repository.GetAllAsync();
            }
            
            return list.Select(m => new ManufacturerDto
            {
                Id = m.Id,
                Code = m.Code,
                Name = m.Name,
                Email = m.Email,
                Phone = m.Phone
            });
        }

        public async Task<ManufacturerDto?> GetByIdAsync(int id)
        {
            var m = await _repository.GetByIdAsync(id);
            if (m == null) return null;

            return new ManufacturerDto
            {
                Id = m.Id,
                Code = m.Code,
                Name = m.Name,
                Email = m.Email,
                Phone = m.Phone
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateManufacturerDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Check for duplicate name (exclude current entity)
            var duplicateName = await _repository.GetByNameAsync(dto.Name);
            if (duplicateName != null && duplicateName.Id != id)
                throw new InvalidOperationException("Manufacturer already exist");

            existing.Name = dto.Name;
            existing.Email = dto.Email;
            existing.Phone = dto.Phone;

            await _repository.UpdateAsync(existing);
            return true;
        }

        private async Task<string> GenerateCodeAsync()
        {
            var allManufacturers = await _repository.GetAllAsync();
            var manufacturerCount = allManufacturers.Count();
            var nextNumber = manufacturerCount + 1;
            
            string newCode;
            do
            {
                newCode = $"MAN{nextNumber:D3}";
                var existing = await _repository.GetByCodeAsync(newCode);
                if (existing == null) break;
                nextNumber++;
            } while (true);

            return newCode;
        }
    }
}
