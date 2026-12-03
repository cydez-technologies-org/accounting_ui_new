using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class LoginDto
    {
        [Required]
        [Phone]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public string? CountryCode { get; set; }

        // Optional device info for active-device tracking. Does not affect login when omitted.
        public string? DeviceId { get; set; }

        public string? DeviceName { get; set; }

        public string? Platform { get; set; }
    }
}
