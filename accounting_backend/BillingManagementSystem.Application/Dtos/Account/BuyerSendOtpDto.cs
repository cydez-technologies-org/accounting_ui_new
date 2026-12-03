using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class BuyerSendOtpDto
    {
        [Required]
        [Phone]
        [MaxLength(20)]
        public string MobileNumber { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? FullName { get; set; }
    }
}
