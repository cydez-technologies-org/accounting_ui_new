using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.TaxConfiguration
{
    public class CreateCountryTaxSettingDto
    {
        [Required]
        [MaxLength(100)]
        public string CountryName { get; set; } = string.Empty;

        [Required]
        [MaxLength(5)]
        public string CountryCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        public string DialCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string TaxName { get; set; } = string.Empty;

        [Required]
        [MaxLength(5)]
        public string Currency { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        public string CurrencySymbol { get; set; } = string.Empty;

        public List<decimal> TaxRates { get; set; } = new();
    }
}
