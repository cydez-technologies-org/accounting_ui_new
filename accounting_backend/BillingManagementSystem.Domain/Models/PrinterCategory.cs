using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class PrinterCategory
    {
        [Key]
        public int Id { get; set; }

        public int PrinterId { get; set; }
        public Printer Printer { get; set; } = null!;

        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;
    }
}
