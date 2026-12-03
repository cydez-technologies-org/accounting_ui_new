using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Category
{
    public class UpdateCategoryDto
    {
        [Required]
        [MaxLength(200)]
        public string CategoryName { get; set; } = string.Empty;
    }
}
