using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class PaymentServices
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        // Payment methods - initially only cash, credit, split are enabled
        public bool Cash { get; set; } = true;
        public bool Card { get; set; } = false;
        public bool Upi { get; set; } = false;
        public bool Credit { get; set; } = true;
        public bool Split { get; set; } = true;

        // Required when Card is enabled
        [MaxLength(50)]
        public string? BankAccountNumber { get; set; }

        // Required when UPI is enabled
        [MaxLength(100)]
        public string? UpiId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
