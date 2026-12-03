using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class ConfirmStoreDeleteDto
    {
        [Required]
        public string Otp { get; set; } = string.Empty;
    }
}
