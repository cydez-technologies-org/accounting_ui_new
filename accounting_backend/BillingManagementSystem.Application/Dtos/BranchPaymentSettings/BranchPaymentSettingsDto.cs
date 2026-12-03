using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.BranchPaymentSettings
{
    // Response DTOs
    public class BranchPaymentSettingsDto
    {
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string? SelectedPosTerminal { get; set; }
        public string? SelectedUPI { get; set; }
        public List<PosTerminalDto> PosTerminals { get; set; } = new();
        public List<UpiAccountDto> UpiAccounts { get; set; } = new();
    }

    public class PosTerminalDto
    {
        public int Id { get; set; }
        public string TerminalName { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
    }

    public class UpiAccountDto
    {
        public int Id { get; set; }
        public string UpiId { get; set; } = string.Empty;
        public string? AccountName { get; set; }
        public bool IsDefault { get; set; }
    }

    // Request DTOs
    public class CreatePosTerminalDto
    {
        public int BranchId { get; set; }

        [Required]
        [MaxLength(100)]
        public string TerminalName { get; set; } = string.Empty;

        public bool IsDefault { get; set; } = false;
    }

    public class CreateUpiAccountDto
    {
        public int BranchId { get; set; }

        [Required]
        [MaxLength(100)]
        public string UpiId { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? AccountName { get; set; }

        public bool IsDefault { get; set; } = false;
    }

    public class SetDefaultPosTerminalDto
    {
        public int BranchId { get; set; }
        public int PosTerminalId { get; set; }
    }

    public class SetDefaultUpiAccountDto
    {
        public int BranchId { get; set; }
        public int UpiAccountId { get; set; }
    }
}
