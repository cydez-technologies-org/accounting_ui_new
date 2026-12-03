using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class BranchTable
    {
        [Key]
        public int Id { get; set; }

        public int BranchId { get; set; }

        [MaxLength(50)]
        public string TableNo { get; set; } = string.Empty;

        [MaxLength(100)]
        public string TableName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string TableType { get; set; } = "Dine in";

        [ForeignKey("BranchId")]
        public Branch? Branch { get; set; }
    }
}
