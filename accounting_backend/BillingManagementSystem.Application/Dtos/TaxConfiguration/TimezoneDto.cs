namespace BillingManagementSystem.Application.Dtos.TaxConfiguration
{
    public class TimezoneDto
    {
        public string CountryName { get; set; } = string.Empty;
        public string CountryCode { get; set; } = string.Empty;
        public string TimeZone { get; set; } = string.Empty;
        public string UtcOffset { get; set; } = string.Empty;
        public string TimeFormat { get; set; } = string.Empty;
    }
}
