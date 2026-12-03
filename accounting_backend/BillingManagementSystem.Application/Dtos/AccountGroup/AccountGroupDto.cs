using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.AccountGroup
{
    public class AccountGroupDto
    {
        public int Id { get; set; }
        public string GroupCode { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public int BaseGroupId { get; set; }
        public string BaseGroupName { get; set; } = string.Empty;
        public AccountGroupCategory Category { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class CreateAccountGroupDto
    {
        public required string GroupName { get; set; }
        public required int BaseGroupId { get; set; } // 1-9 from base groups list
    }

    public class UpdateAccountGroupDto
    {
        public required string GroupName { get; set; }
        public required int BaseGroupId { get; set; } // 1-9 from base groups list
    }
}
