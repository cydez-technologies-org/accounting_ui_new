using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterEntry
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [MaxLength(20)]
        public string ReferenceNumber { get; set; } = string.Empty;

        public int TemplateId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        public ServiceRegisterEntryStatus Status { get; set; } = ServiceRegisterEntryStatus.Pending;

        [Column(TypeName = "decimal(18,2)")]
        public decimal ItemsTotalAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        public int? BranchId { get; set; }

        public int? CustomerId { get; set; }

        public bool InvoiceGenerated { get; set; } = false;

        [MaxLength(50)]
        public string? InvoiceBillNo { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        // Navigation
        public ICollection<ServiceRegisterEntryField> Entries { get; set; } = new List<ServiceRegisterEntryField>();
        public ICollection<ServiceRegisterEntryItem> Items { get; set; } = new List<ServiceRegisterEntryItem>();
    }
}
