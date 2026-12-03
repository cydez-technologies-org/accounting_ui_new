using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Channel
{
    public class CreateChannelDto
    {
        [Required]
        [MaxLength(200)]
        public string ChannelName { get; set; } = string.Empty;
    }
}
