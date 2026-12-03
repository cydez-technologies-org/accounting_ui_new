using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterFieldOption
    {
        [Key]
        public int Id { get; set; }

        public int FieldId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string OptionValue { get; set; }

        public int DisplayOrder { get; set; } = 0;

        // Navigation
        public ServiceRegisterField? Field { get; set; }
    }
}
