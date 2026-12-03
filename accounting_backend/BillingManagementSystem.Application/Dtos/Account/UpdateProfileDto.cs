using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class UpdateProfileDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Phone]
        public string? Phone { get; set; }
    }
}
