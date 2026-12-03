using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Manufacturer
{
    public class ManufacturerDto
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Code is required.")]
        [MaxLength(50, ErrorMessage = "Code cannot exceed 50 characters.")]
        public string Code { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        [MaxLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
        public string Name { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email format.")]
        [MaxLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$", ErrorMessage = "Invalid email format.")]
        public string Email { get; set; }

        [MaxLength(20, ErrorMessage = "Phone cannot exceed 20 characters.")]
        public string Phone { get; set; }
    }
}
