using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.IceRack
{
    public class SaveIceRackDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        [MaxLength(100)]
        public string RackName { get; set; } = string.Empty;

        public int SubRackCount { get; set; }
    }
}
