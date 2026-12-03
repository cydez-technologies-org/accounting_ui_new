using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.ReceiptTemplate
{
    public class PrintSetupDto
    {
        [MaxLength(50)]
        public string? FontFamily { get; set; }

        [Range(8, 36)]
        public int? FontSize { get; set; }

        [Range(-2.0, 10.0)]
        public double? LetterSpacing { get; set; }

        public bool? ReceiptPrintTaxDetails { get; set; }

        [MaxLength(100)]
        public string? ReceiptTitle { get; set; }

        public bool? RetailBillShowLogo { get; set; }

        public bool? KotGenerateBillShowLogo { get; set; }

        public bool? KotSettleBillShowLogo { get; set; }
    }
}
