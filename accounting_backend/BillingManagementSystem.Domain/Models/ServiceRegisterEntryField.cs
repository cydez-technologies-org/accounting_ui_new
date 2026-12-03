using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterEntryField
    {
        [Key]
        public int Id { get; set; }

        public int EntryId { get; set; }

        public int FieldId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string FieldName { get; set; }

        public string? Value { get; set; }

        [MaxLength(50)]
        public string? ValueType { get; set; }

        [MaxLength(150)]
        public string? SectionName { get; set; }

        // Navigation
        public ServiceRegisterEntry Entry { get; set; } = null!;
    }
}
