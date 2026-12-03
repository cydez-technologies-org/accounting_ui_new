using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.CustomerArea
{
    public class UpdateCustomerAreaDto
    {
        [Required]
        [MaxLength(200)]
        public string AreaName { get; set; } = string.Empty;
    }
}
