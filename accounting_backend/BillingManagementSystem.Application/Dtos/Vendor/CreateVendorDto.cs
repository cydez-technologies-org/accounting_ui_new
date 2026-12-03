using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Vendor
{
    public class CreateVendorDto
    {
        [Required]
        [MaxLength(200)]
        public string VendorName { get; set; }

        [MaxLength(150)]
        public string? ContactPerson { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(15)]
        public string? GstNumber { get; set; }

        public decimal OpeningBalance { get; set; }
    }
}
