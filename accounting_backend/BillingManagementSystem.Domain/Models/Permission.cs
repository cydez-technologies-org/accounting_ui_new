using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class Permission
    {
        public int Id { get; set; }
        public string PermissionCode { get; set; } = string.Empty;  // e.g., "UPDATE_PRICE_IN_BILL"
        public string PermissionName { get; set; } = string.Empty;  // e.g., "Update Price in Bill"
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        // Navigation
        public ICollection<UserPermission>? UserPermissions { get; set; }
    }
}
