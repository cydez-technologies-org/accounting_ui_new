using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.ReceiptTemplate
{
    public class ReceiptTemplateResponse
    {
        public bool Success { get; set; }
        public List<ReceiptTemplateDto> Data { get; set; } = new();
    }

    public class ReceiptTemplateDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string PaperSize { get; set; } = string.Empty;
        public bool IsPremium { get; set; }
        public bool IsApplied { get; set; }
        public ReceiptTemplateSettings DefaultSettings { get; set; } = new();
    }

    public class ReceiptTemplateSettings
    {
        public bool ShowLogo { get; set; }
        public bool ShowQrCode { get; set; }
        public bool ShowBarcode { get; set; }
        public bool ShowMrp { get; set; }
        public bool ShowSavings { get; set; }
        public bool ShowTaxBreakdown { get; set; }
        public bool ShowAmountInWords { get; set; }
        public bool ShowCashReceived { get; set; }
        public bool ShowBalanceGiven { get; set; }
        public ReceiptHeaderSettings? Header { get; set; }
        public ReceiptFooterSettings? Footer { get; set; }
        public ReceiptItemColumnSettings? ItemColumns { get; set; }
    }

    public class ReceiptItemColumnSettings
    {
        public bool ShowHsn { get; set; }
        public bool ShowMrp { get; set; }
        public bool ShowRate { get; set; }
    }

    public class ReceiptHeaderSettings
    {
        public bool ShowStoreName { get; set; }
        public bool ShowStoreAddress { get; set; }
        public bool ShowStorePhone { get; set; }
        public bool ShowGstNumber { get; set; }
        public bool ShowCustomerName { get; set; }
    }

    public class ReceiptFooterSettings
    {
        public bool ShowThankYouMessage { get; set; }
        public string ThankYouMessage { get; set; } = string.Empty;
        public bool ShowReturnPolicy { get; set; }
        public string? ReturnPolicyText { get; set; }
        public bool ShowOutstandingAmount { get; set; }
        public string? CustomMessage { get; set; }
    }

    // DTOs for tenant-specific receipt settings
    public class ReceiptSettingsResponse
    {
        public bool Success { get; set; }
        public ReceiptSettingsDto? Data { get; set; }
        public string? Message { get; set; }
    }

    public class ReceiptSettingsDto
    {
        public int Id { get; set; }
        public string TemplateId { get; set; } = "standard_80mm";
        public string? TemplateName { get; set; }
        public string? Description { get; set; }
        public string PaperSize { get; set; } = "80mm";
        public bool IsPremium { get; set; } = false;
        public ReceiptDefaultSettings DefaultSettings { get; set; } = new();
    }

    public class ReceiptDefaultSettings
    {
        public bool ShowLogo { get; set; } = true;
        public bool ShowQrCode { get; set; } = false;
        public bool ShowBarcode { get; set; } = true;
        public bool ShowMrp { get; set; } = true;
        public bool ShowSavings { get; set; } = true;
        public bool ShowTaxBreakdown { get; set; } = true;
        public bool ShowAmountInWords { get; set; } = false;
        public bool ShowCashReceived { get; set; } = false;
        public bool ShowBalanceGiven { get; set; } = false;
        public ReceiptHeaderSettings Header { get; set; } = new();
        public ReceiptFooterSettings Footer { get; set; } = new();
        public ReceiptItemColumnSettings ItemColumns { get; set; } = new();
    }

    public class UpdateReceiptSettingsDto
    {
        [RegularExpression(@"^(compact_58mm|standard_58mm|standard_80mm|detailed_80mm|retail_80mm_qr|standard_a4|detailed_a4)$", 
            ErrorMessage = "Invalid template ID")]
        public string? TemplateId { get; set; }
        
        [RegularExpression(@"^(58mm|80mm|A4)$", ErrorMessage = "Paper size must be 58mm, 80mm, or A4")]
        public string? PaperSize { get; set; }
        public UpdateReceiptDefaultSettings? DefaultSettings { get; set; }
    }

    public class UpdateReceiptDefaultSettings
    {
        public bool? ShowLogo { get; set; }
        public bool? ShowQrCode { get; set; }
        public bool? ShowBarcode { get; set; }
        public bool? ShowMrp { get; set; }
        public bool? ShowSavings { get; set; }
        public bool? ShowTaxBreakdown { get; set; }
        public bool? ShowAmountInWords { get; set; }
        public bool? ShowCashReceived { get; set; }
        public bool? ShowBalanceGiven { get; set; }
        public UpdateReceiptHeaderSettings? Header { get; set; }
        public UpdateReceiptFooterSettings? Footer { get; set; }
        public UpdateReceiptItemColumnSettings? ItemColumns { get; set; }
    }

    public class UpdateReceiptItemColumnSettings
    {
        public bool? ShowHsn { get; set; }
        public bool? ShowMrp { get; set; }
        public bool? ShowRate { get; set; }
    }

    public class UpdateReceiptHeaderSettings
    {
        public bool? ShowStoreName { get; set; }
        public bool? ShowStoreAddress { get; set; }
        public bool? ShowStorePhone { get; set; }
        public bool? ShowGstNumber { get; set; }
        public bool? ShowCustomerName { get; set; }
    }

    public class UpdateReceiptFooterSettings
    {
        public bool? ShowThankYouMessage { get; set; }
        [MaxLength(200, ErrorMessage = "Thank you message cannot exceed 200 characters")]
        public string? ThankYouMessage { get; set; }
        public bool? ShowReturnPolicy { get; set; }
        [MaxLength(500, ErrorMessage = "Return policy text cannot exceed 500 characters")]
        public string? ReturnPolicyText { get; set; }
        public bool? ShowOutstandingAmount { get; set; }
        [MaxLength(500, ErrorMessage = "Custom message cannot exceed 500 characters")]
        public string? CustomMessage { get; set; }
    }
}
