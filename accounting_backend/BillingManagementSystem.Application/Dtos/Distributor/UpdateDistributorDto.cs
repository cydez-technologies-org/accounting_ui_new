using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Distributor
{
    public class UpdateDistributorDto
    {
        [Required(ErrorMessage = "Company name is required")]
        [MaxLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Address { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email format")]
        [MaxLength(150)]
        public string? Email { get; set; }

        [Phone(ErrorMessage = "Invalid phone number")]
        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        [MaxLength(100)]
        public string? Location { get; set; }

        [MaxLength(200)]
        public string? ContactPersonName { get; set; }

        [EmailAddress(ErrorMessage = "Invalid contact person email")]
        [MaxLength(150)]
        public string? ContactPersonEmail { get; set; }

        [Phone(ErrorMessage = "Invalid contact person phone")]
        [MaxLength(20)]
        public string? ContactPersonPhone { get; set; }

        [MaxLength(100)]
        public string? BusinessType { get; set; }

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        [MaxLength(253)]
        public string? Domain { get; set; }

        public IFormFile? Logo { get; set; }
    }
}
