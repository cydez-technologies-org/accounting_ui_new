using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Ledger
{
    public class LedgerDto
    {
        public int Id { get; set; }

        public string? LedgerCode { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; }

        [Required]
        public int AccountGroupId { get; set; }
        public string? AccountGroupName { get; set; }

        public int? StoreId { get; set; }
        public string? StoreName { get; set; }

        public int? BranchId { get; set; }
        public string? BranchName { get; set; }

        public decimal BalanceAmount { get; set; }
        public decimal ExcessAmount { get; set; }
    }
}
