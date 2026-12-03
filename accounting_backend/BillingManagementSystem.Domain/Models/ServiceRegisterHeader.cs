using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterHeader
    {
        [Key]
        public int Id { get; set; }

        public int TemplateId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string HeaderName { get; set; }

        public int DisplayOrder { get; set; } = 0;

        // Navigation
        public ServiceRegisterTemplate? Template { get; set; }
        public ICollection<ServiceRegisterField> Fields { get; set; } = new List<ServiceRegisterField>();
    }
}
