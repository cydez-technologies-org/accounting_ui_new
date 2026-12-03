using BillingManagementSystem.Application.Dtos.ReceiptTemplate;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/receipt-templates")]
    [Authorize]
    public class ReceiptTemplatesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public ReceiptTemplatesController(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        [HttpGet]
        public async Task<ActionResult<ReceiptTemplateResponse>> GetReceiptTemplates()
        {
            // Get current tenant's applied template
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            var currentSettings = await _db.ReceiptSettings
                .FirstOrDefaultAsync(rs => rs.StoreId == storeId && 
                    (branchId == null || rs.BranchId == null || rs.BranchId == branchId));
            var appliedTemplateId = currentSettings?.TemplateId ?? "standard_80mm";

            var templates = new List<ReceiptTemplateDto>
            {
                new ReceiptTemplateDto
                {
                    Id = "compact_58mm",
                    Name = "Compact 58mm",
                    Description = "Minimal receipt for 58mm thermal printers",
                    PaperSize = "58mm",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "compact_58mm",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = false,
                        ShowQrCode = false,
                        ShowBarcode = true,
                        ShowMrp = false,
                        ShowSavings = false,
                        ShowTaxBreakdown = false,
                        ShowAmountInWords = false,
                        ShowCashReceived = false,
                        ShowBalanceGiven = false,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = false,
                            ShowCustomerName = false
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you!",
                            ShowReturnPolicy = false,
                            ReturnPolicyText = null,
                            ShowOutstandingAmount = false,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = false,
                            ShowMrp = false,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "standard_58mm",
                    Name = "Standard 58mm",
                    Description = "Standard receipt for 58mm printers with tax details",
                    PaperSize = "58mm",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "standard_58mm",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = false,
                        ShowQrCode = false,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = false,
                        ShowCashReceived = false,
                        ShowBalanceGiven = false,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for shopping!",
                            ShowReturnPolicy = false,
                            ReturnPolicyText = null,
                            ShowOutstandingAmount = true,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = false,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "standard_80mm",
                    Name = "Standard 80mm",
                    Description = "Standard receipt for 80mm thermal printers",
                    PaperSize = "80mm",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "standard_80mm",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = true,
                        ShowQrCode = false,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = false,
                        ShowCashReceived = false,
                        ShowBalanceGiven = false,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for shopping with us!",
                            ShowReturnPolicy = false,
                            ReturnPolicyText = null,
                            ShowOutstandingAmount = true,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = false,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "detailed_80mm",
                    Name = "Detailed 80mm",
                    Description = "Detailed receipt with complete information",
                    PaperSize = "80mm",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "detailed_80mm",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = true,
                        ShowQrCode = false,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = true,
                        ShowCashReceived = true,
                        ShowBalanceGiven = true,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for your business!",
                            ShowReturnPolicy = true,
                            ReturnPolicyText = "Returns accepted within 7 days with receipt.",
                            ShowOutstandingAmount = true,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = true,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "retail_80mm_qr",
                    Name = "Retail 80mm with QR",
                    Description = "Retail receipt with QR code for UPI payment",
                    PaperSize = "80mm",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "retail_80mm_qr",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = true,
                        ShowQrCode = true,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = false,
                        ShowCashReceived = true,
                        ShowBalanceGiven = true,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for shopping with us!",
                            ShowReturnPolicy = false,
                            ReturnPolicyText = null,
                            ShowOutstandingAmount = true,
                            CustomMessage = "Scan QR for easy UPI payment"
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = false,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "standard_a4",
                    Name = "Standard A4",
                    Description = "Standard A4 invoice for laser/inkjet printers",
                    PaperSize = "A4",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "standard_a4",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = true,
                        ShowQrCode = false,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = true,
                        ShowCashReceived = false,
                        ShowBalanceGiven = false,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for your business!",
                            ShowReturnPolicy = true,
                            ReturnPolicyText = "Returns accepted within 7 days with original invoice.",
                            ShowOutstandingAmount = true,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = true,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                },
                new ReceiptTemplateDto
                {
                    Id = "detailed_a4",
                    Name = "Detailed A4",
                    Description = "Detailed A4 invoice with full tax breakdown and HSN codes",
                    PaperSize = "A4",
                    IsPremium = false,
                    IsApplied = appliedTemplateId == "detailed_a4",
                    DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = true,
                        ShowQrCode = true,
                        ShowBarcode = true,
                        ShowMrp = true,
                        ShowSavings = true,
                        ShowTaxBreakdown = true,
                        ShowAmountInWords = true,
                        ShowCashReceived = true,
                        ShowBalanceGiven = true,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = true,
                            ShowStoreAddress = true,
                            ShowStorePhone = true,
                            ShowGstNumber = true,
                            ShowCustomerName = true
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = true,
                            ThankYouMessage = "Thank you for your business!",
                            ShowReturnPolicy = true,
                            ReturnPolicyText = "Returns accepted within 7 days with original invoice.",
                            ShowOutstandingAmount = true,
                            CustomMessage = null
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = true,
                            ShowMrp = true,
                            ShowRate = true
                        }
                    }
                }
            };

            // If there are saved settings, update the applied template with user's custom settings
            if (currentSettings != null)
            {
                var appliedTemplate = templates.FirstOrDefault(t => t.Id == appliedTemplateId);
                if (appliedTemplate != null)
                {
                    appliedTemplate.DefaultSettings = new ReceiptTemplateSettings
                    {
                        ShowLogo = currentSettings.ShowLogo,
                        ShowQrCode = currentSettings.ShowQrCode,
                        ShowBarcode = currentSettings.ShowBarcode,
                        ShowMrp = currentSettings.ShowMrp,
                        ShowSavings = currentSettings.ShowSavings,
                        ShowTaxBreakdown = currentSettings.ShowTaxBreakdown,
                        ShowAmountInWords = currentSettings.ShowAmountInWords,
                        ShowCashReceived = currentSettings.ShowCashReceived,
                        ShowBalanceGiven = currentSettings.ShowBalanceGiven,
                        Header = new ReceiptHeaderSettings
                        {
                            ShowStoreName = currentSettings.ShowStoreName,
                            ShowStoreAddress = currentSettings.ShowStoreAddress,
                            ShowStorePhone = currentSettings.ShowStorePhone,
                            ShowGstNumber = currentSettings.ShowGstNumber,
                            ShowCustomerName = currentSettings.ShowCustomerName
                        },
                        Footer = new ReceiptFooterSettings
                        {
                            ShowThankYouMessage = currentSettings.ShowThankYouMessage,
                            ThankYouMessage = currentSettings.ThankYouMessage,
                            ShowReturnPolicy = currentSettings.ShowReturnPolicy,
                            ReturnPolicyText = currentSettings.ReturnPolicyText,
                            ShowOutstandingAmount = currentSettings.ShowOutstandingAmount,
                            CustomMessage = currentSettings.CustomFooterText
                        },
                        ItemColumns = new ReceiptItemColumnSettings
                        {
                            ShowHsn = currentSettings.ShowItemHsn,
                            ShowMrp = currentSettings.ShowItemMrp,
                            ShowRate = currentSettings.ShowItemRate
                        }
                    };
                }
            }

            return Ok(new ReceiptTemplateResponse
            {
                Success = true,
                Data = templates
            });
        }

        // Template definitions for lookup
        private static readonly Dictionary<string, (string Name, string Description, bool IsPremium)> TemplateInfo = new()
        {
            { "compact_58mm", ("Compact 58mm", "Minimal receipt for 58mm thermal printers", false) },
            { "standard_58mm", ("Standard 58mm", "Standard receipt for 58mm printers with tax details", false) },
            { "standard_80mm", ("Standard 80mm", "Standard receipt for 80mm thermal printers", false) },
            { "detailed_80mm", ("Detailed 80mm", "Detailed receipt with complete information", false) },
            { "retail_80mm_qr", ("Retail 80mm with QR", "Retail receipt with QR code for UPI payment", false) },
            { "standard_a4", ("Standard A4", "Standard A4 invoice for laser/inkjet printers", false) },
            { "detailed_a4", ("Detailed A4", "Detailed A4 invoice with full tax breakdown and HSN codes", false) }
        };

        /// <summary>
        /// Get the current tenant's receipt settings
        /// </summary>
        [HttpGet("/api/receipt-settings")]
        public async Task<ActionResult<ReceiptSettingsResponse>> GetReceiptSettings()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var settings = await _db.ReceiptSettings
                .FirstOrDefaultAsync(rs => rs.StoreId == storeId && 
                    (branchId == null || rs.BranchId == null || rs.BranchId == branchId));

            if (settings == null)
            {
                // Return default settings if none exist
                return Ok(new ReceiptSettingsResponse
                {
                    Success = true,
                    Data = MapToDto(null),
                    Message = "Using default settings"
                });
            }

            return Ok(new ReceiptSettingsResponse
            {
                Success = true,
                Data = MapToDto(settings)
            });
        }

        /// <summary>
        /// Update the current tenant's receipt settings
        /// </summary>
        [HttpPut("/api/receipt-settings")]
        public async Task<ActionResult<ReceiptSettingsResponse>> UpdateReceiptSettings([FromBody] UpdateReceiptSettingsDto dto)
        {
            try
            {
                // Validate model state
                if (!ModelState.IsValid)
                {
                    return BadRequest(new ReceiptSettingsResponse
                    {
                        Success = false,
                        Message = string.Join("; ", ModelState.Values
                            .SelectMany(v => v.Errors)
                            .Select(e => e.ErrorMessage))
                    });
                }

                var storeId = _tenantService.GetCurrentStoreId();
                var branchId = _tenantService.GetCurrentBranchId();

                var settings = await _db.ReceiptSettings
                    .FirstOrDefaultAsync(rs => rs.StoreId == storeId && 
                        (branchId == null || rs.BranchId == null || rs.BranchId == branchId));

                if (settings == null)
                {
                    // Create new settings for this tenant
                    settings = new ReceiptSettings
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _db.ReceiptSettings.Add(settings);
                }

            // Update fields if provided
            if (dto.TemplateId != null) settings.TemplateId = dto.TemplateId;
            if (dto.PaperSize != null) settings.PaperSize = dto.PaperSize;

            // Update default settings if provided
            if (dto.DefaultSettings != null)
            {
                if (dto.DefaultSettings.ShowLogo.HasValue) settings.ShowLogo = dto.DefaultSettings.ShowLogo.Value;
                if (dto.DefaultSettings.ShowQrCode.HasValue) settings.ShowQrCode = dto.DefaultSettings.ShowQrCode.Value;
                if (dto.DefaultSettings.ShowBarcode.HasValue) settings.ShowBarcode = dto.DefaultSettings.ShowBarcode.Value;
                if (dto.DefaultSettings.ShowMrp.HasValue) settings.ShowMrp = dto.DefaultSettings.ShowMrp.Value;
                if (dto.DefaultSettings.ShowSavings.HasValue) settings.ShowSavings = dto.DefaultSettings.ShowSavings.Value;
                if (dto.DefaultSettings.ShowTaxBreakdown.HasValue) settings.ShowTaxBreakdown = dto.DefaultSettings.ShowTaxBreakdown.Value;
                if (dto.DefaultSettings.ShowAmountInWords.HasValue) settings.ShowAmountInWords = dto.DefaultSettings.ShowAmountInWords.Value;
                if (dto.DefaultSettings.ShowCashReceived.HasValue) settings.ShowCashReceived = dto.DefaultSettings.ShowCashReceived.Value;
                if (dto.DefaultSettings.ShowBalanceGiven.HasValue) settings.ShowBalanceGiven = dto.DefaultSettings.ShowBalanceGiven.Value;

                // Update header settings if provided
                if (dto.DefaultSettings.Header != null)
                {
                    if (dto.DefaultSettings.Header.ShowStoreName.HasValue) settings.ShowStoreName = dto.DefaultSettings.Header.ShowStoreName.Value;
                    if (dto.DefaultSettings.Header.ShowStoreAddress.HasValue) settings.ShowStoreAddress = dto.DefaultSettings.Header.ShowStoreAddress.Value;
                    if (dto.DefaultSettings.Header.ShowStorePhone.HasValue) settings.ShowStorePhone = dto.DefaultSettings.Header.ShowStorePhone.Value;
                    if (dto.DefaultSettings.Header.ShowGstNumber.HasValue) settings.ShowGstNumber = dto.DefaultSettings.Header.ShowGstNumber.Value;
                    if (dto.DefaultSettings.Header.ShowCustomerName.HasValue) settings.ShowCustomerName = dto.DefaultSettings.Header.ShowCustomerName.Value;
                }

                // Update footer settings if provided
                if (dto.DefaultSettings.Footer != null)
                {
                    if (dto.DefaultSettings.Footer.ShowThankYouMessage.HasValue) settings.ShowThankYouMessage = dto.DefaultSettings.Footer.ShowThankYouMessage.Value;
                    if (dto.DefaultSettings.Footer.ThankYouMessage != null) settings.ThankYouMessage = dto.DefaultSettings.Footer.ThankYouMessage;
                    if (dto.DefaultSettings.Footer.ShowReturnPolicy.HasValue) settings.ShowReturnPolicy = dto.DefaultSettings.Footer.ShowReturnPolicy.Value;
                    if (dto.DefaultSettings.Footer.ReturnPolicyText != null) settings.ReturnPolicyText = dto.DefaultSettings.Footer.ReturnPolicyText;
                    if (dto.DefaultSettings.Footer.ShowOutstandingAmount.HasValue) settings.ShowOutstandingAmount = dto.DefaultSettings.Footer.ShowOutstandingAmount.Value;
                    if (dto.DefaultSettings.Footer.CustomMessage != null) settings.CustomFooterText = dto.DefaultSettings.Footer.CustomMessage;
                }

                // Update item column settings if provided
                if (dto.DefaultSettings.ItemColumns != null)
                {
                    if (dto.DefaultSettings.ItemColumns.ShowHsn.HasValue) settings.ShowItemHsn = dto.DefaultSettings.ItemColumns.ShowHsn.Value;
                    if (dto.DefaultSettings.ItemColumns.ShowMrp.HasValue) settings.ShowItemMrp = dto.DefaultSettings.ItemColumns.ShowMrp.Value;
                    if (dto.DefaultSettings.ItemColumns.ShowRate.HasValue) settings.ShowItemRate = dto.DefaultSettings.ItemColumns.ShowRate.Value;
                }
            }

            settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                await _db.SaveChangesAsync();

                return Ok(new ReceiptSettingsResponse
                {
                    Success = true,
                    Data = MapToDto(settings),
                    Message = "Receipt settings updated successfully"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ReceiptSettingsResponse
                {
                    Success = false,
                    Message = "An error occurred while updating receipt settings"
                });
            }
        }

        [HttpGet("print-setup")]
        public async Task<ActionResult> GetPrintSetup()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            var settings = await _db.ReceiptSettings
                .FirstOrDefaultAsync(rs => rs.StoreId == storeId &&
                    (branchId == null || rs.BranchId == null || rs.BranchId == branchId));

            return Ok(new
            {
                fontFamily = string.IsNullOrWhiteSpace(settings?.FontFamily) ? "Monospace" : settings.FontFamily,
                fontSize = settings?.FontSize > 0 ? settings.FontSize : 12,
                letterSpacing = settings?.LetterSpacing ?? 0.0,
                receiptPrintTaxDetails = settings?.ReceiptPrintTaxDetails ?? false,
                receiptTitle = string.IsNullOrWhiteSpace(settings?.ReceiptTitle) ? "Invoice" : settings.ReceiptTitle,
                retailBillShowLogo = settings?.RetailBillShowLogo ?? false,
                kotGenerateBillShowLogo = settings?.KotGenerateBillShowLogo ?? false,
                kotSettleBillShowLogo = settings?.KotSettleBillShowLogo ?? false
            });
        }

        [HttpPost("print-setup")]
        public async Task<ActionResult> UpdatePrintSetup([FromBody] PrintSetupDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            var settings = await _db.ReceiptSettings
                .FirstOrDefaultAsync(rs => rs.StoreId == storeId &&
                    (branchId == null || rs.BranchId == null || rs.BranchId == branchId));

            if (settings == null)
            {
                settings = new ReceiptSettings
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.ReceiptSettings.Add(settings);
            }

            settings.FontFamily = dto.FontFamily ?? settings.FontFamily;
            settings.FontSize = dto.FontSize ?? settings.FontSize;
            settings.LetterSpacing = dto.LetterSpacing ?? settings.LetterSpacing;
            settings.ReceiptPrintTaxDetails = dto.ReceiptPrintTaxDetails ?? settings.ReceiptPrintTaxDetails;
            if (!string.IsNullOrWhiteSpace(dto.ReceiptTitle))
                settings.ReceiptTitle = dto.ReceiptTitle.Trim();
            settings.RetailBillShowLogo = dto.RetailBillShowLogo ?? settings.RetailBillShowLogo;
            settings.KotGenerateBillShowLogo = dto.KotGenerateBillShowLogo ?? settings.KotGenerateBillShowLogo;
            settings.KotSettleBillShowLogo = dto.KotSettleBillShowLogo ?? settings.KotSettleBillShowLogo;
            settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();

            return Ok(new
            {
                fontFamily = settings.FontFamily,
                fontSize = settings.FontSize,
                letterSpacing = settings.LetterSpacing,
                receiptPrintTaxDetails = settings.ReceiptPrintTaxDetails,
                receiptTitle = settings.ReceiptTitle,
                retailBillShowLogo = settings.RetailBillShowLogo,
                kotGenerateBillShowLogo = settings.KotGenerateBillShowLogo,
                kotSettleBillShowLogo = settings.KotSettleBillShowLogo
            });
        }

        private static ReceiptSettingsDto MapToDto(ReceiptSettings? settings)
        {
            var templateId = settings?.TemplateId ?? "standard_80mm";
            var templateInfo = TemplateInfo.GetValueOrDefault(templateId, ("Standard 80mm", "Standard receipt for 80mm printers", false));

            return new ReceiptSettingsDto
            {
                Id = settings?.Id ?? 0,
                TemplateId = templateId,
                TemplateName = templateInfo.Item1,
                Description = templateInfo.Item2,
                PaperSize = settings?.PaperSize ?? "80mm",
                IsPremium = templateInfo.Item3,
                DefaultSettings = new ReceiptDefaultSettings
                {
                    ShowLogo = settings?.ShowLogo ?? true,
                    ShowQrCode = settings?.ShowQrCode ?? false,
                    ShowBarcode = settings?.ShowBarcode ?? true,
                    ShowMrp = settings?.ShowMrp ?? true,
                    ShowSavings = settings?.ShowSavings ?? true,
                    ShowTaxBreakdown = settings?.ShowTaxBreakdown ?? true,
                    ShowAmountInWords = settings?.ShowAmountInWords ?? false,
                    ShowCashReceived = settings?.ShowCashReceived ?? false,
                    ShowBalanceGiven = settings?.ShowBalanceGiven ?? false,
                    Header = new ReceiptHeaderSettings
                    {
                        ShowStoreName = settings?.ShowStoreName ?? true,
                        ShowStoreAddress = settings?.ShowStoreAddress ?? true,
                        ShowStorePhone = settings?.ShowStorePhone ?? true,
                        ShowGstNumber = settings?.ShowGstNumber ?? true,
                        ShowCustomerName = settings?.ShowCustomerName ?? true
                    },
                    Footer = new ReceiptFooterSettings
                    {
                        ShowThankYouMessage = settings?.ShowThankYouMessage ?? true,
                        ThankYouMessage = settings?.ThankYouMessage ?? "Thank you for shopping!",
                        ShowReturnPolicy = settings?.ShowReturnPolicy ?? false,
                        ReturnPolicyText = settings?.ReturnPolicyText,
                        ShowOutstandingAmount = settings?.ShowOutstandingAmount ?? true,
                        CustomMessage = settings?.CustomFooterText
                    },
                    ItemColumns = new ReceiptItemColumnSettings
                    {
                        ShowHsn = settings?.ShowItemHsn ?? false,
                        ShowMrp = settings?.ShowItemMrp ?? true,
                        ShowRate = settings?.ShowItemRate ?? true
                    }
                }
            };
        }
    }
}
