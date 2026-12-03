using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterTemplateTerm
    {
        [Key]
        public int Id { get; set; }

        public int TemplateId { get; set; }

        [Required]
        [MaxLength(1000)]
        public required string Term { get; set; }

        public int DisplayOrder { get; set; }

        // Navigation
        public ServiceRegisterTemplate Template { get; set; } = null!;
    }
}
