using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Onboarding
{
    public class SendOtpDto
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Phone { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        /// <summary>
        /// ISO 3166-1 alpha-2 country code e.g. "IN", "AE", "GB". Defaults to "IN" if not provided.
        /// </summary>
        public string? Country { get; set; }

        /// <summary>
        /// Dial code e.g. "+91", "+971". Used for WhatsApp formatting.
        /// </summary>
        public string? CountryCode { get; set; }
    }
}
