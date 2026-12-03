using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class BranchBarcodeSetting
    {
        [Key]
        public int Id { get; set; }

        public int BranchId { get; set; }

        public int StoreId { get; set; }

        [Required]
        [MaxLength(50)]
        public string BarcodePrefix { get; set; } = "BAR";

        public int StartingNumber { get; set; } = 1;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public Branch? Branch { get; set; }
    }
}
