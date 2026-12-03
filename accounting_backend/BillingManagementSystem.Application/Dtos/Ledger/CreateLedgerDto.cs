using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Ledger
{
    public class CreateLedgerDto
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; }

        [Required]
        public int AccountGroupId { get; set; }

        public int? BranchId { get; set; }
    }
}
