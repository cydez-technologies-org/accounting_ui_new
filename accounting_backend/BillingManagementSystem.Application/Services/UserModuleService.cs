using BillingManagementSystem.Application.Dtos.UserModule;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class UserModuleService
    {
        private readonly IUserModuleRepository _userModuleRepository;
        private readonly IModuleRepository _moduleRepository;

        public UserModuleService(IUserModuleRepository userModuleRepository, IModuleRepository moduleRepository)
        {
            _userModuleRepository = userModuleRepository;
            _moduleRepository = moduleRepository;
        }

        public async Task<IEnumerable<UserModuleDto>> GetUserModulesAsync(string userId, int storeId)
        {
            var userModules = await _userModuleRepository.GetByUserIdAndStoreIdAsync(userId, storeId);
            return userModules.Select(MapToDto);
        }

        public async Task<IEnumerable<UserModuleDto>> GetModulesByStoreIdAsync(int storeId)
        {
            var userModules = await _userModuleRepository.GetByStoreIdAsync(storeId);
            return userModules.Select(MapToDto);
        }

        public async Task<UserModuleDto> AssignModuleAsync(CreateUserModuleDto createDto, string userId, int storeId)
        {
            // Validate module exists
            var module = await _moduleRepository.GetByIdAsync(createDto.ModuleId);
            if (module == null)
                throw new InvalidOperationException($"Module with ID {createDto.ModuleId} not found");

            // Check if already assigned
            var existing = await _userModuleRepository.GetByUserIdStoreIdAndModuleIdAsync(userId, storeId, createDto.ModuleId);
            if (existing != null)
                throw new InvalidOperationException($"Module '{module.ModuleName}' is already assigned to this user for this store");

            var userModule = new UserModule
            {
                UserId = userId,
                StoreId = storeId,
                ModuleId = createDto.ModuleId,
                ModuleName = module.ModuleName,
                IsActive = true,
                AssignedDate = DateTimeHelper.IndianNow
            };

            var created = await _userModuleRepository.AddAsync(userModule);
            return MapToDto(created);
        }

        public async Task<bool> RemoveModuleAsync(int id, string userId, int storeId)
        {
            var userModule = await _userModuleRepository.GetByIdAsync(id);
            if (userModule == null || userModule.UserId != userId || userModule.StoreId != storeId)
                return false;

            await _userModuleRepository.DeleteAsync(id);
            return true;
        }

        private UserModuleDto MapToDto(UserModule userModule)
        {
            return new UserModuleDto
            {
                Id = userModule.Id,
                UserId = userModule.UserId,
                StoreId = userModule.StoreId,
                ModuleId = userModule.ModuleId,
                ModuleName = userModule.ModuleName,
                IsActive = userModule.IsActive,
                AssignedDate = userModule.AssignedDate
            };
        }
    }
}
