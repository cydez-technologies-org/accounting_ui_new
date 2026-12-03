using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class Printer
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Address { get; set; }

        [Required]
        [MaxLength(20)]
        public string ConnectionType { get; set; } = "bluetooth";

        [MaxLength(10)]
        public string PaperSize { get; set; } = "mm80";

        public bool AutoCut { get; set; } = true;

        public int PrintDensity { get; set; } = 5;

        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        // Multi-tenant
        public int? StoreId { get; set; }

        public bool IsActive { get; set; } = true;

        // Print types (isDefault, isKot, isPrintAll are mutually exclusive; isCash is independent)
        public bool IsDefault { get; set; }
        public bool IsKot { get; set; }
        public bool IsPrintAll { get; set; }
        public bool IsCash { get; set; }

        // Navigation
        public ICollection<PrinterCategory> PrinterCategories { get; set; } = new List<PrinterCategory>();
    }
}
