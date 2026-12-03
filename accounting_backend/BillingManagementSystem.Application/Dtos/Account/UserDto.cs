namespace BillingManagementSystem.Application.Dtos.Account
{
    public class UserDto
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? CountryCode { get; set; }
        public string Role { get; set; } = string.Empty;
        public int? StoreId { get; set; }
        public string? StoreName { get; set; }
        public int? BranchId { get; set; }
        /// <summary>
        /// If user has a specific branch assigned, contains only that branch.
        /// If user has no branch (admin), contains all branches in the store.
        /// </summary>
        public List<BranchInfoDto>? Branches { get; set; }
        /// <summary>
        /// Active module names assigned to this user for the current store.
        /// </summary>
        public List<string> Modules { get; set; } = new();
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; } = true;
        public decimal IncentivePercentage { get; set; }
    }

    public class BranchInfoDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
