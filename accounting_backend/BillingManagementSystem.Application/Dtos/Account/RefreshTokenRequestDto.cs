using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class RefreshTokenRequestDto
    {
        [Required]
        public required string RefreshToken { get; set; }
    }
}
