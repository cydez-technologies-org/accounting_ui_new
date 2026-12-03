using BillingManagementSystem.Application.Dtos.Permission;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PermissionService : IPermissionService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMemoryCache _cache;
        
        // Cache configuration
        private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(5);
        private const string PermissionCacheKeyPrefix = "UserPermissions_";

        public PermissionService(
            ApplicationDbContext context,
            ITenantService tenantService,
            UserManager<ApplicationUser> userManager,
            IMemoryCache cache)
        {
            _context = context;
            _tenantService = tenantService;
            _userManager = userManager;
            _cache = cache;
        }
        
        /// <summary>
        /// Generate cache key for user permissions
        /// </summary>
        private string GetCacheKey(string userId, int storeId) => $"{PermissionCacheKeyPrefix}{storeId}_{userId}";
        
        /// <summary>
        /// Invalidate cache for a specific user
        /// </summary>
        public void InvalidateUserCache(string userId, int storeId)
        {
            var cacheKey = GetCacheKey(userId, storeId);
            _cache.Remove(cacheKey);
        }

        /// <summary>
        /// Get all available permissions with isGranted based on current user's role
        /// Admin/Manager: all isGranted = true
        /// Staff: isGranted = false by default, true only if explicitly assigned
        /// </summary>
        public async Task<IEnumerable<PermissionDto>> GetAllPermissionsAsync(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            
            // Get user's role
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return await _context.Permissions
                    .Where(p => p.IsActive)
                    .Select(p => new PermissionDto
                    {
                        Id = p.Id,
                        PermissionCode = p.PermissionCode,
                        PermissionName = p.PermissionName,
                        Description = p.Description,
                        IsActive = p.IsActive,
                        IsGranted = false
                    })
                    .ToListAsync();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var isAdminOrManager = roles.Contains("Administrator") || roles.Contains("Manager");

            // Get all active permissions
            var allPermissions = await _context.Permissions
                .Where(p => p.IsActive)
                .ToListAsync();

            // Get user's explicit permission settings from database
            var userPermissionSettings = storeId.HasValue
                ? await _context.UserPermissions
                    .Where(up => up.UserId == userId && up.StoreId == storeId.Value)
                    .ToDictionaryAsync(up => up.PermissionId, up => up.IsGranted)
                : new Dictionary<int, bool>();

            if (isAdminOrManager)
            {
                // Admin/Manager have ALL permissions by default
                // But can be explicitly disabled if set to false in database
                return allPermissions.Select(p => new PermissionDto
                {
                    Id = p.Id,
                    PermissionCode = p.PermissionCode,
                    PermissionName = p.PermissionName,
                    Description = p.Description,
                    IsActive = p.IsActive,
                    IsGranted = userPermissionSettings.ContainsKey(p.Id) 
                        ? userPermissionSettings[p.Id] 
                        : true
                }).ToList();
            }

            // Staff: Get all permissions with isGranted = false by default
            // Only explicitly assigned permissions will be true
            return allPermissions.Select(p => new PermissionDto
            {
                Id = p.Id,
                PermissionCode = p.PermissionCode,
                PermissionName = p.PermissionName,
                Description = p.Description,
                IsActive = p.IsActive,
                IsGranted = userPermissionSettings.ContainsKey(p.Id) 
                    ? userPermissionSettings[p.Id] 
                    : false
            }).ToList();
        }

        /// <summary>
        /// Get permissions for a specific user (tenant-filtered)
        /// Administrator and Manager have all permissions by default
        /// Staff must have explicit permissions assigned
        /// Uses caching to reduce database calls
        /// </summary>
        public async Task<UserPermissionsResponseDto?> GetUserPermissionsAsync(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return null;

            var cacheKey = GetCacheKey(userId, storeId.Value);
            
            // Try to get from cache first
            if (_cache.TryGetValue(cacheKey, out UserPermissionsResponseDto? cachedResult))
            {
                return cachedResult;
            }

            // Verify user belongs to this store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);

            if (storeUser == null)
                return null;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return null;

            // Get user's role
            var roles = await _userManager.GetRolesAsync(user);
            var isAdminOrManager = roles.Contains("Administrator") || roles.Contains("Manager");

            List<PermissionDto> permissionsList;

            // Get all active permissions
            var allPermissions = await _context.Permissions
                .Where(p => p.IsActive)
                .ToListAsync();

            // Get user's explicit permission settings from database
            var userPermissionSettings = await _context.UserPermissions
                .Where(up => up.UserId == userId && up.StoreId == storeId.Value)
                .ToDictionaryAsync(up => up.PermissionId, up => up.IsGranted);

            if (isAdminOrManager)
            {
                // Administrator and Manager have ALL permissions by default (IsGranted = true)
                // But can be explicitly disabled if set to false in database
                permissionsList = allPermissions.Select(p => new PermissionDto
                {
                    Id = p.Id,
                    PermissionCode = p.PermissionCode,
                    PermissionName = p.PermissionName,
                    Description = p.Description,
                    IsActive = p.IsActive,
                    // Default true for Admin/Manager, but respect explicit false in database
                    IsGranted = userPermissionSettings.ContainsKey(p.Id) 
                        ? userPermissionSettings[p.Id] 
                        : true
                }).ToList();
            }
            else
            {
                // Staff: Get ALL permissions but with IsGranted = false by default
                // Only explicitly assigned permissions will be true
                permissionsList = allPermissions.Select(p => new PermissionDto
                {
                    Id = p.Id,
                    PermissionCode = p.PermissionCode,
                    PermissionName = p.PermissionName,
                    Description = p.Description,
                    IsActive = p.IsActive,
                    // Default false for Staff, true only if explicitly granted
                    IsGranted = userPermissionSettings.ContainsKey(p.Id) 
                        ? userPermissionSettings[p.Id] 
                        : false
                }).ToList();
            }

            var result = new UserPermissionsResponseDto
            {
                UserId = userId,
                UserName = user.FullName,
                UserEmail = user.Email,
                Permissions = permissionsList
            };
            
            // Store in cache
            var cacheOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(CacheExpiration);
            _cache.Set(cacheKey, result, cacheOptions);

            return result;
        }

        /// <summary>
        /// Assign or revoke permission for user (toggle behavior, tenant-filtered)
        /// </summary>
        public async Task<(bool Success, string Message)> AssignPermissionAsync(AssignPermissionDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var grantedBy = _tenantService.GetCurrentUserId();

            if (!storeId.HasValue)
                return (false, "Store context not found");

            // Verify user belongs to this store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == dto.UserId && su.StoreId == storeId.Value);

            if (storeUser == null)
                return (false, "User not found in this store");

            // Verify permission exists
            var permission = await _context.Permissions.FindAsync(dto.PermissionId);
            if (permission == null || !permission.IsActive)
                return (false, "Permission not found or inactive");

            // Verify branch belongs to store (if specified)
            if (dto.BranchId.HasValue)
            {
                var branch = await _context.Branches
                    .FirstOrDefaultAsync(b => b.Id == dto.BranchId.Value && b.StoreId == storeId.Value);
                if (branch == null)
                    return (false, "Branch not found in this store");
            }

            // Check if permission already exists
            var existingPermission = await _context.UserPermissions
                .FirstOrDefaultAsync(up => 
                    up.UserId == dto.UserId && 
                    up.PermissionId == dto.PermissionId && 
                    up.StoreId == storeId.Value &&
                    up.BranchId == dto.BranchId);

            if (existingPermission != null)
            {
                // Update existing permission
                existingPermission.IsGranted = dto.IsGranted;
                existingPermission.GrantedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                existingPermission.GrantedBy = grantedBy;
            }
            else
            {
                // Create new permission assignment
                var userPermission = new UserPermission
                {
                    UserId = dto.UserId,
                    PermissionId = dto.PermissionId,
                    StoreId = storeId.Value,
                    BranchId = dto.BranchId,
                    IsGranted = dto.IsGranted,
                    GrantedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    GrantedBy = grantedBy
                };
                _context.UserPermissions.Add(userPermission);
            }

            await _context.SaveChangesAsync();
            
            // Invalidate cache for this user
            InvalidateUserCache(dto.UserId, storeId.Value);
            
            var action = dto.IsGranted ? "granted" : "revoked";
            return (true, $"Permission {action} successfully");
        }

        /// <summary>
        /// Bulk update permissions for a user (tenant-filtered)
        /// Updates multiple permissions in a single transaction
        /// Admin can use branchId = null (all branches) or specific branch
        /// Manager must use their own branch
        /// </summary>
        public async Task<(bool Success, string Message)> BulkUpdatePermissionsAsync(string userId, BulkUpdatePermissionsDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var grantedBy = _tenantService.GetCurrentUserId();
            var currentUserBranchId = _tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
                return (false, "Unable to identify your store. Please log in again.");

            if (string.IsNullOrEmpty(grantedBy))
                return (false, "Unable to identify your account. Please log in again.");

            // Get current user's role
            var currentUser = await _userManager.FindByIdAsync(grantedBy);
            if (currentUser == null)
                return (false, "Your user account was not found. Please log in again.");

            var roles = await _userManager.GetRolesAsync(currentUser);
            var isAdmin = roles.Contains("Administrator");

            // Enforce branch restrictions based on role
            int? effectiveBranchId;
            if (isAdmin)
            {
                // Admin can use null (all branches) or specific branch
                effectiveBranchId = dto.BranchId;
            }
            else
            {
                // Manager must use their own branch (ignore dto.BranchId)
                if (!currentUserBranchId.HasValue)
                    return (false, "Your branch information is not configured. Please contact your administrator.");
                    
                effectiveBranchId = currentUserBranchId.Value;
            }

            if (dto.Permissions == null || !dto.Permissions.Any())
                return (false, "Please select at least one permission to update.");

            // Get target user info for better error messages
            var targetUser = await _userManager.FindByIdAsync(userId);
            var targetUserName = targetUser?.FullName ?? targetUser?.Email ?? "The user";

            // Verify user belongs to this store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);

            if (storeUser == null)
                return (false, $"{targetUserName} does not belong to your store.");

            // For Manager, verify target user is in the same branch
            if (!isAdmin && storeUser.BranchId != effectiveBranchId)
            {
                var targetBranch = await _context.Branches.FindAsync(storeUser.BranchId);
                var targetBranchName = targetBranch?.BranchName ?? "another branch";
                return (false, $"You can only manage permissions for users in your branch. {targetUserName} belongs to {targetBranchName}.");
            }

            // Verify branch belongs to store (if specified)
            if (effectiveBranchId.HasValue)
            {
                var branch = await _context.Branches
                    .FirstOrDefaultAsync(b => b.Id == effectiveBranchId.Value && b.StoreId == storeId.Value);
                if (branch == null)
                    return (false, "The specified branch does not exist or does not belong to your store.");
            }

            // Get all permission IDs to validate they exist
            var permissionIds = dto.Permissions.Select(p => p.PermissionId).ToList();
            var validPermissions = await _context.Permissions
                .Where(p => permissionIds.Contains(p.Id) && p.IsActive)
                .ToListAsync();

            if (validPermissions.Count != permissionIds.Count)
            {
                var invalidIds = permissionIds.Except(validPermissions.Select(p => p.Id)).ToList();
                return (false, $"Invalid permission ID(s): {string.Join(", ", invalidIds)}. Please refresh and try again.");
            }

            // Get existing user permissions for this store/branch
            var existingPermissions = await _context.UserPermissions
                .Where(up => up.UserId == userId && 
                             up.StoreId == storeId.Value && 
                             up.BranchId == effectiveBranchId &&
                             permissionIds.Contains(up.PermissionId))
                .ToListAsync();

            var grantedCount = 0;
            var revokedCount = 0;

            foreach (var permUpdate in dto.Permissions)
            {
                var existing = existingPermissions.FirstOrDefault(ep => ep.PermissionId == permUpdate.PermissionId);

                if (existing != null)
                {
                    // Update existing
                    existing.IsGranted = permUpdate.IsGranted;
                    existing.GrantedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    existing.GrantedBy = grantedBy;
                }
                else
                {
                    // Create new
                    var newPermission = new UserPermission
                    {
                        UserId = userId,
                        PermissionId = permUpdate.PermissionId,
                        StoreId = storeId.Value,
                        BranchId = effectiveBranchId,
                        IsGranted = permUpdate.IsGranted,
                        GrantedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        GrantedBy = grantedBy
                    };
                    _context.UserPermissions.Add(newPermission);
                }

                if (permUpdate.IsGranted)
                    grantedCount++;
                else
                    revokedCount++;
            }

            await _context.SaveChangesAsync();

            // Invalidate cache for this user
            InvalidateUserCache(userId, storeId.Value);

            // Build descriptive success message
            var messageParts = new List<string>();
            if (grantedCount > 0)
                messageParts.Add($"{grantedCount} permission(s) granted");
            if (revokedCount > 0)
                messageParts.Add($"{revokedCount} permission(s) revoked");

            return (true, $"Permissions updated for {targetUserName}: {string.Join(", ", messageParts)}.");
        }

        /// <summary>
        /// Revoke permission from user (tenant-filtered)
        /// </summary>
        public async Task<(bool Success, string Message)> RevokePermissionAsync(string userId, int permissionId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return (false, "Store context not found");

            var userPermission = await _context.UserPermissions
                .FirstOrDefaultAsync(up => 
                    up.UserId == userId && 
                    up.PermissionId == permissionId && 
                    up.StoreId == storeId.Value &&
                    up.IsGranted);

            if (userPermission == null)
                return (false, "Permission not found for this user");

            userPermission.IsGranted = false;
            await _context.SaveChangesAsync();
            
            // Invalidate cache for this user
            InvalidateUserCache(userId, storeId.Value);

            return (true, "Permission revoked successfully");
        }

        /// <summary>
        /// Check if user has a specific permission
        /// Administrator and Manager have all permissions by default
        /// Staff must have explicit permissions assigned
        /// Uses cached permissions for faster lookups
        /// </summary>
        public async Task<bool> HasPermissionAsync(string userId, string permissionCode, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return false;

            // Get user's role
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return false;

            var roles = await _userManager.GetRolesAsync(user);
            
            // Administrator and Manager have ALL permissions by default
            if (roles.Contains("Administrator") || roles.Contains("Manager"))
            {
                // Verify the permission code exists and is active
                return await _context.Permissions
                    .AnyAsync(p => p.PermissionCode == permissionCode && p.IsActive);
            }

            // For Staff, use cached permissions for faster lookup
            var userPermissions = await GetUserPermissionsAsync(userId);
            if (userPermissions == null)
                return false;

            // Check if user has the permission
            var hasPermission = userPermissions.Permissions.Any(p => p.PermissionCode == permissionCode);
            
            // If branchId is specified and permission exists, we need to check branch-specific permissions
            // This requires a more detailed check that considers BranchId
            if (hasPermission && branchId.HasValue)
            {
                // Check if permission is for all branches (null) or specific branch
                return await _context.UserPermissions
                    .Include(up => up.Permission)
                    .AnyAsync(up => 
                        up.UserId == userId && 
                        up.Permission!.PermissionCode == permissionCode &&
                        up.StoreId == storeId.Value &&
                        up.IsGranted &&
                        (up.BranchId == null || up.BranchId == branchId.Value));
            }

            return hasPermission;
        }

        /// <summary>
        /// Get all user permissions for a store (admin view)
        /// </summary>
        public async Task<IEnumerable<UserPermissionDto>> GetAllUserPermissionsAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<UserPermissionDto>();

            var userPermissions = await _context.UserPermissions
                .Include(up => up.Permission)
                .Include(up => up.Branch)
                .Include(up => up.User)
                .Where(up => up.StoreId == storeId.Value && up.IsGranted)
                .ToListAsync();

            return userPermissions.Select(up => new UserPermissionDto
            {
                Id = up.Id,
                UserId = up.UserId,
                UserName = up.User?.FullName,
                UserEmail = up.User?.Email,
                PermissionId = up.PermissionId,
                PermissionCode = up.Permission?.PermissionCode ?? string.Empty,
                PermissionName = up.Permission?.PermissionName ?? string.Empty,
                StoreId = up.StoreId,
                BranchId = up.BranchId,
                BranchName = up.Branch?.BranchName,
                IsGranted = up.IsGranted,
                GrantedAt = up.GrantedAt
            });
        }
    }
}
