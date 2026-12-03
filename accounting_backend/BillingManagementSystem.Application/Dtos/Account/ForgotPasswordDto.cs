using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class ForgotPasswordDto
    {
        [Required]
        [Phone]
        public string PhoneNumber { get; set; } = string.Empty;

        public string? CountryCode { get; set; }
    }
}
