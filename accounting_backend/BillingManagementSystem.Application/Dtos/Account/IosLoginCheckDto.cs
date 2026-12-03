using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class IosLoginCheckDto
    {
        [Required]
        public string Number { get; set; } = string.Empty;
    }
}
