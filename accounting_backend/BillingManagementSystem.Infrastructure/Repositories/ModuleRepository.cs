using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ModuleRepository : IModuleRepository
    {
        private readonly ApplicationDbContext _context;

        public ModuleRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Module>> GetAllAsync()
        {
            return await _context.Modules
                .Where(m => m.IsActive)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
        }

        public async Task<Module?> GetByIdAsync(int id)
        {
            return await _context.Modules
                .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        }

        public async Task<Module?> GetByNameAsync(string moduleName)
        {
            return await _context.Modules
                .FirstOrDefaultAsync(m => m.ModuleName.ToLower() == moduleName.ToLower() && m.IsActive);
        }

        public async Task<Module> AddAsync(Module module)
        {
            _context.Modules.Add(module);
            await _context.SaveChangesAsync();
            return module;
        }

        public async Task UpdateAsync(Module module)
        {
            module.UpdatedDate = DateTimeHelper.IndianNow;
            _context.Modules.Update(module);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var module = await _context.Modules.FindAsync(id);
            if (module != null)
            {
                module.IsActive = false;
                module.UpdatedDate = DateTimeHelper.IndianNow;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<IEnumerable<Module>> SearchAsync(string searchQuery)
        {
            if (string.IsNullOrWhiteSpace(searchQuery))
            {
                return await GetAllAsync();
            }

            var query = searchQuery.ToLower();
            return await _context.Modules
                .Where(m => m.IsActive &&
                       (m.ModuleName.ToLower().Contains(query) ||
                        m.Id.ToString().Contains(query)))
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
        }
    }
}
