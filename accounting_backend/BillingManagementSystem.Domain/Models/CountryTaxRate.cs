using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class CountryTaxRate
    {
        [Key]
        public int Id { get; set; }

        public int CountryTaxSettingId { get; set; }

        public decimal Rate { get; set; }

        public CountryTaxSetting CountryTaxSetting { get; set; } = null!;
    }
}
