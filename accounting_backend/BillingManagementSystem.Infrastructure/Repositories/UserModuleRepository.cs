using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class UserModuleRepository : IUserModuleRepository
    {
        private readonly ApplicationDbContext _context;

        public UserModuleRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<UserModule>> GetByUserIdAndStoreIdAsync(string userId, int storeId)
        {
            return await _context.UserModules
                .Where(um => um.UserId == userId && um.StoreId == storeId && um.IsActive)
                .OrderByDescending(um => um.AssignedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<UserModule>> GetByStoreIdAsync(int storeId)
        {
            return await _context.UserModules
                .Where(um => um.StoreId == storeId && um.IsActive)
                .OrderByDescending(um => um.AssignedDate)
                .ToListAsync();
        }

        public async Task<UserModule?> GetByIdAsync(int id)
        {
            return await _context.UserModules
                .FirstOrDefaultAsync(um => um.Id == id && um.IsActive);
        }

        public async Task<UserModule?> GetByUserIdStoreIdAndModuleIdAsync(string userId, int storeId, int moduleId)
        {
            return await _context.UserModules
                .FirstOrDefaultAsync(um => um.UserId == userId 
                    && um.StoreId == storeId 
                    && um.ModuleId == moduleId 
                    && um.IsActive);
        }

        public async Task<UserModule> AddAsync(UserModule userModule)
        {
            _context.UserModules.Add(userModule);
            await _context.SaveChangesAsync();
            return userModule;
        }

        public async Task DeleteAsync(int id)
        {
            var userModule = await _context.UserModules.FindAsync(id);
            if (userModule != null)
            {
                userModule.IsActive = false;
                await _context.SaveChangesAsync();
            }
        }
    }
}
