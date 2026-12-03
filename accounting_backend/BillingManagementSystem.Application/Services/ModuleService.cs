using BillingManagementSystem.Application.Dtos.Module;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class ModuleService
    {
        private readonly IModuleRepository _moduleRepository;

        public ModuleService(IModuleRepository moduleRepository)
        {
            _moduleRepository = moduleRepository;
        }

        public async Task<IEnumerable<ModuleDto>> GetAllModulesAsync()
        {
            var modules = await _moduleRepository.GetAllAsync();
            return modules.Select(MapToDto);
        }

        public async Task<ModuleDto?> GetModuleByIdAsync(int id)
        {
            var module = await _moduleRepository.GetByIdAsync(id);
            return module != null ? MapToDto(module) : null;
        }

        public async Task<ModuleDto> CreateModuleAsync(CreateModuleDto createDto, string? userId = null)
        {
            // Check if module with same name already exists
            var existing = await _moduleRepository.GetByNameAsync(createDto.ModuleName);
            if (existing != null)
                throw new InvalidOperationException($"Module with name '{createDto.ModuleName}' already exists");

            var module = new Module
            {
                ModuleName = createDto.ModuleName,
                CreatedDate = DateTimeHelper.IndianNow,
                UpdatedDate = DateTimeHelper.IndianNow,
                CreatedBy = userId,
                UpdatedBy = userId,
                IsActive = true
            };

            var createdModule = await _moduleRepository.AddAsync(module);
            return MapToDto(createdModule);
        }

        public async Task<ModuleDto?> UpdateModuleAsync(int id, UpdateModuleDto updateDto, string? userId = null)
        {
            var module = await _moduleRepository.GetByIdAsync(id);
            if (module == null) return null;

            // Check if another module with same name exists
            var existing = await _moduleRepository.GetByNameAsync(updateDto.ModuleName);
            if (existing != null && existing.Id != id)
                throw new InvalidOperationException($"Module with name '{updateDto.ModuleName}' already exists");

            module.ModuleName = updateDto.ModuleName;
            module.UpdatedBy = userId;
            module.UpdatedDate = DateTimeHelper.IndianNow;

            await _moduleRepository.UpdateAsync(module);
            return MapToDto(module);
        }

        public async Task<bool> DeleteModuleAsync(int id)
        {
            var module = await _moduleRepository.GetByIdAsync(id);
            if (module == null) return false;

            await _moduleRepository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<ModuleDto>> SearchModulesAsync(string searchQuery)
        {
            var modules = await _moduleRepository.SearchAsync(searchQuery);
            return modules.Select(MapToDto);
        }

        private ModuleDto MapToDto(Module module)
        {
            return new ModuleDto
            {
                Id = module.Id,
                ModuleName = module.ModuleName,
                IsActive = module.IsActive,
                CreatedBy = module.CreatedBy,
                UpdatedBy = module.UpdatedBy,
                CreatedDate = module.CreatedDate,
                UpdatedDate = module.UpdatedDate
            };
        }
    }
}
