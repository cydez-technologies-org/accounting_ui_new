using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Channel
{
    public class UpdateChannelDto
    {
        [Required]
        [MaxLength(200)]
        public string ChannelName { get; set; } = string.Empty;
    }
}
