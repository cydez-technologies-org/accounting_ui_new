using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class BuyerRegisterDto
    {
        [Required]
        [MaxLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [Phone]
        [MaxLength(20)]
        public string MobileNumber { get; set; } = string.Empty;

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [MinLength(6)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [MaxLength(6)]
        public string Otp { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Location { get; set; }
    }
}
