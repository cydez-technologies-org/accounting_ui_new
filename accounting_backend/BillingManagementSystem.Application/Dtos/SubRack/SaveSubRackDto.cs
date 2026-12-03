using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.SubRack
{
    public class SaveSubRackDto
    {
        [Required]
        public int RackId { get; set; }

        [Required]
        [MaxLength(100)]
        public string SubRackName { get; set; } = string.Empty;
    }
}
