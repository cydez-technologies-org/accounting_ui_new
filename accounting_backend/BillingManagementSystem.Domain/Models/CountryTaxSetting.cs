using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class CountryTaxSetting
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public required string CountryName { get; set; }

        [Required]
        [MaxLength(5)]
        public required string CountryCode { get; set; }

        [Required]
        [MaxLength(10)]
        public required string DialCode { get; set; }

        [Required]
        [MaxLength(20)]
        public required string TaxName { get; set; }

        [Required]
        [MaxLength(5)]
        public required string Currency { get; set; }

        [Required]
        [MaxLength(10)]
        public required string CurrencySymbol { get; set; }

        public ICollection<CountryTaxRate> TaxRates { get; set; } = new List<CountryTaxRate>();
    }
}
