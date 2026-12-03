using BillingManagementSystem.Application.Dtos.Permission;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPermissionService
    {
        // Get all available permissions (with isGranted based on current user's role)
        Task<IEnumerable<PermissionDto>> GetAllPermissionsAsync(string userId);
        
        // Get permissions for a specific user (tenant-filtered)
        Task<UserPermissionsResponseDto?> GetUserPermissionsAsync(string userId);
        
        // Assign permission to user (tenant-filtered)
        Task<(bool Success, string Message)> AssignPermissionAsync(AssignPermissionDto dto);
        
        // Bulk update permissions for a user (tenant-filtered)
        Task<(bool Success, string Message)> BulkUpdatePermissionsAsync(string userId, BulkUpdatePermissionsDto dto);
        
        // Revoke permission from user (tenant-filtered)
        Task<(bool Success, string Message)> RevokePermissionAsync(string userId, int permissionId);
        
        // Check if user has a specific permission (for use in other services)
        Task<bool> HasPermissionAsync(string userId, string permissionCode, int? branchId = null);
        
        // Get all user permissions for a store (admin view)
        Task<IEnumerable<UserPermissionDto>> GetAllUserPermissionsAsync();
        
        // Invalidate cached permissions for a user (e.g. after profile update)
        void InvalidateUserCache(string userId, int storeId);
    }
}
