using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BillingManagementSystem.Application.Dtos.AccountGroup;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class AccountGroupService : IAccountGroupService
    {
        private readonly BillingManagementSystem.Infrastructure.ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public AccountGroupService(BillingManagementSystem.Infrastructure.ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        private static (string Name, AccountGroupCategory Category) GetBaseGroupInfo(int baseGroupId, bool throwOnInvalid = true)
        {
            return baseGroupId switch
            {
                1 => ("Capital Account", AccountGroupCategory.Liability),
                2 => ("Current Asset", AccountGroupCategory.Asset),
                3 => ("Current Liability", AccountGroupCategory.Liability),
                4 => ("Direct Expense", AccountGroupCategory.Expense),
                5 => ("Direct Income", AccountGroupCategory.Income),
                6 => ("Fixed Asset", AccountGroupCategory.Asset),
                7 => ("InDirect Expense", AccountGroupCategory.Expense),
                8 => ("InDirect Income", AccountGroupCategory.Income),
                9 => ("LongTerm Liability", AccountGroupCategory.Liability),
                _ => throwOnInvalid 
                    ? throw new ArgumentException($"Invalid BaseGroupId: {baseGroupId}. Must be between 1 and 9.")
                    : ("Unknown", AccountGroupCategory.Asset)
            };
        }

        public async Task<AccountGroupDto> CreateAsync(CreateAccountGroupDto dto)
        {
            // Validate and get base group info
            var (baseGroupName, category) = GetBaseGroupInfo(dto.BaseGroupId);

            // Check if account group already exists (only in tenant's own groups)
            var storeId = _tenantService.GetCurrentStoreId();
            var existing = await _db.AccountGroups
                .Where(a => a.StoreId == storeId && a.GroupName == dto.GroupName)
                .FirstOrDefaultAsync();

            if (existing != null)
            {
                throw new ArgumentException($"Account Group with name '{dto.GroupName}' already exists.");
            }

            // Retry logic to handle concurrent requests (race condition on GroupCode)
            const int maxRetries = 3;
            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                try
                {
<<<<<<< HEAD
                    // Generate group code (only for tenant's own groups, excluding defaults)
                    var groupCode = await AccountGroupCodeGenerator.GetNextCodeAsync(_db, storeId);
=======
                    // Generate group code from the highest existing GRP<number> code in this store.
                    // Using the newest row (by Id) is unreliable: a non-GRP code on the latest row
                    // would reset numbering to GRP001 and collide with existing codes.
                    var existingCodes = await _db.AccountGroups
                        .Where(g => g.StoreId == storeId && g.GroupCode.StartsWith("GRP"))
                        .Select(g => g.GroupCode)
                        .ToListAsync();

                    int maxNumber = existingCodes
                        .Select(code => int.TryParse(code.Substring(3), out int n) ? n : 0)
                        .DefaultIfEmpty(0)
                        .Max();

                    var groupCode = $"GRP{maxNumber + 1:D3}";
>>>>>>> 37b19fbd6dbd219159146f1c7a7bf58fb143a474

                    var entity = new AccountGroup
                    {
                        StoreId = storeId,
                        GroupCode = groupCode,
                        GroupName = dto.GroupName,
                        BaseGroupId = dto.BaseGroupId,
                        Category = category
                    };

                    _db.AccountGroups.Add(entity);
                    await _db.SaveChangesAsync();

                    return new AccountGroupDto
                    {
                        Id = entity.Id,
                        GroupCode = entity.GroupCode,
                        GroupName = entity.GroupName,
                        BaseGroupId = entity.BaseGroupId,
                        BaseGroupName = baseGroupName,
                        Category = entity.Category,
                        CreatedDate = entity.CreatedDate,
                        ModifiedDate = entity.ModifiedDate
                    };
                }
                catch (DbUpdateException ex) when (
                    ex.InnerException?.Message.Contains("IX_AccountGroups_GroupCode_StoreId") == true ||
                    ex.InnerException?.Message.Contains("unique") == true)
                {
                    // Unique constraint violation - another concurrent request created the same code
                    if (attempt == maxRetries - 1)
                    {
                        // All retries exhausted: surface a meaningful error instead of the raw DB exception
                        throw new InvalidOperationException(
                            "Unable to generate unique Account Group code after multiple attempts. Please try again.", ex);
                    }

                    // Clear the tracked entity and retry with fresh data
                    _db.ChangeTracker.Clear();
                    await Task.Delay(50 * (attempt + 1)); // Brief delay with linear backoff
                }
            }

            // Unreachable: the loop either returns or throws on the final attempt
            throw new InvalidOperationException("Unable to generate unique Account Group code after multiple attempts. Please try again.");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _db.AccountGroups
                .FilterByTenant(_tenantService)
                .Include(a => a.Ledgers)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (existing == null) return false;

            // Prevent deletion of default groups
            if (existing.StoreId == null)
            {
                throw new InvalidOperationException($"Cannot delete default Account Group '{existing.GroupName}'. Default groups are system-wide and cannot be modified.");
            }

            // Check if group has associated ledgers
            if (existing.Ledgers != null && existing.Ledgers.Any())
            {
                throw new InvalidOperationException($"Cannot delete Account Group '{existing.GroupName}' because it has {existing.Ledgers.Count} associated ledger(s). Please remove or reassign the ledgers first.");
            }

            _db.AccountGroups.Remove(existing);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<AccountGroupDto>> GetAllAsync()
        {
            var list = await _db.AccountGroups
                .FilterByTenant(_tenantService)
                .ToListAsync();

            return list.Select(a => new AccountGroupDto
            {
                Id = a.Id,
                GroupCode = a.GroupCode,
                GroupName = a.GroupName,
                BaseGroupId = a.BaseGroupId,
                BaseGroupName = GetBaseGroupInfo(a.BaseGroupId, throwOnInvalid: false).Name,
                Category = a.Category,
                CreatedDate = a.CreatedDate,
                ModifiedDate = a.ModifiedDate
            });
        }

        public async Task<AccountGroupDto?> GetByIdAsync(int id)
        {
            var entity = await _db.AccountGroups
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (entity == null) return null;

            return new AccountGroupDto
            {
                Id = entity.Id,
                GroupCode = entity.GroupCode,
                GroupName = entity.GroupName,
                BaseGroupId = entity.BaseGroupId,
                BaseGroupName = GetBaseGroupInfo(entity.BaseGroupId, throwOnInvalid: false).Name,
                Category = entity.Category,
                CreatedDate = entity.CreatedDate,
                ModifiedDate = entity.ModifiedDate
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateAccountGroupDto dto)
        {
            // Validate and get base group info
            var (_, category) = GetBaseGroupInfo(dto.BaseGroupId);

            var existing = await _db.AccountGroups
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (existing == null) return false;

            // Prevent modification of default groups
            if (existing.StoreId == null)
            {
                throw new InvalidOperationException($"Cannot update default Account Group '{existing.GroupName}'. Default groups are system-wide and cannot be modified.");
            }

            // Check if new name conflicts with another group (only in tenant's own groups)
            var storeId = _tenantService.GetCurrentStoreId();
            var duplicate = await _db.AccountGroups
                .Where(a => a.StoreId == storeId && a.GroupName == dto.GroupName && a.Id != id)
                .FirstOrDefaultAsync();

            if (duplicate != null)
            {
                throw new ArgumentException($"Account Group with name '{dto.GroupName}' already exists.");
            }

            existing.GroupName = dto.GroupName;
            existing.BaseGroupId = dto.BaseGroupId;
            existing.Category = category;
            existing.ModifiedDate = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();
            return true;
        }
    }
}
