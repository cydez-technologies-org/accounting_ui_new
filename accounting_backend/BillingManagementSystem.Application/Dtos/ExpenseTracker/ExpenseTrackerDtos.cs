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
    }

    public class ExpenseTrackerEntryDto
    {
        public int Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime Date { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>One row of the from/to report, with the running balance after this entry.</summary>
    public class ExpenseTrackerReportRowDto
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? Note { get; set; }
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

        public List<ExpenseTrackerReportRowDto> Entries { get; set; } = new();
    }
}
