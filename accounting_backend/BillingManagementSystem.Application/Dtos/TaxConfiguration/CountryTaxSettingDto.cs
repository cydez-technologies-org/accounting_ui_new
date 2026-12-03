namespace BillingManagementSystem.Application.Dtos.TaxConfiguration
{
    public class CountryTaxSettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string DialCode { get; set; } = string.Empty;
        public string TaxName { get; set; } = string.Empty;
        public string Currency { get; set; } = string.Empty;
        public string CurrencySymbol { get; set; } = string.Empty;
        public List<decimal> TaxRates { get; set; } = new();
    }
}
