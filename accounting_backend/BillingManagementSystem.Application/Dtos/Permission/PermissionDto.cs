namespace BillingManagementSystem.Application.Dtos.Permission
{
    public class PermissionDto
    {
        public int Id { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public bool IsGranted { get; set; } = true; // Default true for Admin/Manager
    }

    public class UserPermissionDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public int PermissionId { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public int StoreId { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public bool IsGranted { get; set; }
        public DateTime GrantedAt { get; set; }
    }

    public class AssignPermissionDto
    {
        public string UserId { get; set; } = string.Empty;
        public int PermissionId { get; set; }
        public int? BranchId { get; set; }  // null = all branches
        public bool IsGranted { get; set; } = true; // true = grant, false = revoke
    }

    /// <summary>
    /// DTO for bulk updating user permissions
    /// </summary>
    public class BulkUpdatePermissionsDto
    {
        public int? BranchId { get; set; }  // null = all branches (Admin only)
        public List<PermissionUpdateItem> Permissions { get; set; } = new();
    }

    public class PermissionUpdateItem
    {
        public int PermissionId { get; set; }
        public bool IsGranted { get; set; }
    }

    public class UserPermissionsResponseDto
    {
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public List<PermissionDto> Permissions { get; set; } = new();
    }
}
