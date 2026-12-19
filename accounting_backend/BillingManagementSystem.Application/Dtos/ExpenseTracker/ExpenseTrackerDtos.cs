using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.ExpenseTracker
{
    /// <summary>Body for POST and PUT /api/ExpenseTracker</summary>
    public class SaveExpenseTrackerEntryDto
    {
        /// <summary>"income" or "expense" (case-insensitive)</summary>
        [Required]
        [MaxLength(20)]
        public string Type { get; set; } = string.Empty;

        [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero")]
        public decimal Amount { get; set; }

        [Required]
        public DateTime Date { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        /// <summary>"cash" or "bank" (case-insensitive). Defaults to Cash.</summary>
        [MaxLength(20)]
        public string? PaymentMethod { get; set; }

        /// <summary>"actual" or "planned" (case-insensitive). Defaults to Actual.</summary>
        [MaxLength(20)]
        public string? Status { get; set; }
    }

    /// <summary>Body for PATCH /api/ExpenseTracker/{id}/status</summary>
    public class UpdateExpenseTrackerStatusDto
    {
        /// <summary>"actual" or "planned"</summary>
        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = string.Empty;
    }

    public class ExpenseTrackerEntryDto
    {
        public int Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime Date { get; set; }
        public string? Note { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>
    /// One row of the from/to report, with the running balance after this entry.
    /// Planned rows show their Amount but have Income/Expense = 0 and leave Balance unchanged.
    /// </summary>
    public class ExpenseTrackerReportRowDto
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? Note { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public decimal Income { get; set; }
        public decimal Expense { get; set; }
        public decimal Balance { get; set; }
    }

    public class ExpenseTrackerReportDto
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }

        /// <summary>Income minus expense of all entries before FromDate.</summary>
        public decimal OpeningBalance { get; set; }

        public decimal TotalIncome { get; set; }
        public decimal TotalExpense { get; set; }

        /// <summary>OpeningBalance + TotalIncome - TotalExpense</summary>
        public decimal ClosingBalance { get; set; }

        /// <summary>Actual entries only, split by payment method.</summary>
        public decimal CashBalance { get; set; }
        public decimal BankBalance { get; set; }

        /// <summary>Planned entries in the range (not included in any total or balance above).</summary>
        public decimal PlannedIncome { get; set; }
        public decimal PlannedExpense { get; set; }

        public List<ExpenseTrackerReportRowDto> Entries { get; set; } = new();
    }
}
