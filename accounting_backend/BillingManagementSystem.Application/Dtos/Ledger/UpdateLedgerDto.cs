using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Ledger
{
    public class UpdateLedgerDto
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; }

        [Required]
        public int AccountGroupId { get; set; }
    }
}
