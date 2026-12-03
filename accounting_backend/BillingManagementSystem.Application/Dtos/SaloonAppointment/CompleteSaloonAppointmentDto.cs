namespace BillingManagementSystem.Application.Dtos.SaloonAppointment
{
    public class CompleteSaloonAppointmentDto
    {
        public decimal? RemainingAmount { get; set; }
        public string? RemainingAmountMethod { get; set; }
        public string? Status { get; set; } = "completed";
    }
}
