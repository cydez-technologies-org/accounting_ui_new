using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class UserPermission
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public int PermissionId { get; set; }
        public int StoreId { get; set; }
        public int? BranchId { get; set; }  // null means permission applies to all branches
        public bool IsGranted { get; set; } = true;
        public DateTime GrantedAt { get; set; } = DateTimeHelper.IndianNow;
        public string? GrantedBy { get; set; }  // UserId of who granted the permission

        // Navigation properties
        public Permission? Permission { get; set; }
        public Store? Store { get; set; }
        public Branch? Branch { get; set; }
        public ApplicationUser? User { get; set; }
    }
}
