namespace BillingManagementSystem.Application.Dtos.Quotation
{
    public class OpticalEyeDto
    {
        public decimal? Sph { get; set; }
        public decimal? Cyl { get; set; }
        public int? Axis { get; set; }
        public decimal? Add { get; set; }
        public string? Prism { get; set; }
        public decimal? Pd { get; set; }
    }

    public class AdvancePaymentDetailDto
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}
