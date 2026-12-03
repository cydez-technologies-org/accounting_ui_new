using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class InvoiceController : ControllerBase
    {
        private readonly IInvoiceService _service;
        private readonly IInvoicePdfService _pdfService;
        private readonly ILogger<InvoiceController> _logger;
        private readonly IPosService _posService;

        public InvoiceController(IInvoiceService service, IInvoicePdfService pdfService, ILogger<InvoiceController> logger, IPosService posService)
        {
            _service = service;
            _pdfService = pdfService;
            _logger = logger;
            _posService = posService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? customerId = null, [FromQuery] int? branchId = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null, [FromQuery] string? paymentMethod = null, [FromQuery] int? vendorId = null)
        {
            // paymentMethod (optional): All, Split Payment, Credit, UPI, Card, Cash
            if (customerId.HasValue)
            {
                var result = await _service.GetByCustomerIdAsync(customerId.Value, branchId, fromDate, toDate, paymentMethod);
                return Ok(result);
            }
            else
            {
                var result = await _service.GetAllAsync(branchId, fromDate, toDate, paymentMethod, vendorId);
                return Ok(result);
            }
        }

        [HttpGet("{id}/items")]
        public async Task<IActionResult> GetItems(int id)
        {
            var result = await _service.GetItemsByInvoiceIdAsync(id);
            return Ok(result);
        }

        /// <summary>
        /// Get invoice PDF - PUBLIC endpoint with token validation (for WhatsApp preview)
        /// </summary>
        [HttpGet("pdf/{**billNo}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPdf(string billNo, [FromQuery] string token)
        {
            try
            {
                // Token is required for security
                if (string.IsNullOrWhiteSpace(token))
                {
                    _logger.LogWarning("PDF access attempted without token for invoice {BillNo}", billNo);
                    return Unauthorized("Token is required");
                }

                // Validate token and extract storeId
                var tokenData = _pdfService.ValidateShareToken(token);
                if (!tokenData.isValid)
                {
                    _logger.LogWarning("Token validation failed for invoice {BillNo}: {Reason}", billNo, tokenData.errorReason);
                    
                    // Try to get store name for better error page
                    var storeName = await _pdfService.GetStoreNameAsync(tokenData.storeId);
                    
                    // Return a beautiful, branded error page
                    var errorHtml = GenerateErrorPage(billNo, tokenData.errorReason ?? "Invalid link", storeName);
                    return Content(errorHtml, "text/html");
                }

                var (_, storeId, tokenBillNo, _) = tokenData;

                // Verify billNo matches token
                if (!string.Equals(tokenBillNo, billNo, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("BillNo mismatch: URL {UrlBillNo} vs Token {TokenBillNo}", billNo, tokenBillNo);
                    return Unauthorized("Token mismatch");
                }

                // Get PDF using validated storeId (bypasses tenant service)
                var pdfBytes = await _pdfService.GetPdfByTokenAsync(storeId, billNo);

                if (pdfBytes == null)
                {
                    return NotFound("Invoice not found");
                }

                // Return PDF with inline disposition so it opens in browser for preview
                // User can download from browser's PDF viewer if needed
                Response.Headers.Append("Content-Disposition", $"inline; filename=\"Invoice_{billNo}.pdf\"");
                return File(pdfBytes, "application/pdf");
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid billNo format: {BillNo}", billNo);
                return BadRequest("Invalid invoice number format");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating PDF for invoice {BillNo}", billNo);
                return StatusCode(500, "Failed to generate invoice PDF");
            }
        }

        /// <summary>
        /// Get share information for an invoice
        /// Returns PDF URL and pre-formatted messages for WhatsApp/SMS
        /// </summary>
        [HttpGet("share/{**billNo}")]
        public async Task<IActionResult> GetShareInfo(string billNo)
        {
            try
            {
                // Invoice numbers can contain slashes (e.g. "TP/ET/46-f/1"), so the catch-all
                // route above also absorbs requests meant for the WhatsApp endpoint below
                // (whose {billNo}/whatsapp/{phone} route only matches slash-free bill numbers).
                // Detect that case here and delegate instead of failing with "Invoice not found".
                const string whatsAppMarker = "/whatsapp/";
                var whatsAppIndex = billNo.LastIndexOf(whatsAppMarker, StringComparison.OrdinalIgnoreCase);
                if (whatsAppIndex >= 0)
                {
                    var actualBillNo = billNo.Substring(0, whatsAppIndex);
                    var phone = billNo.Substring(whatsAppIndex + whatsAppMarker.Length);
                    if (!string.IsNullOrEmpty(actualBillNo) && !string.IsNullOrEmpty(phone))
                    {
                        return await GetWhatsAppShareUrl(actualBillNo, phone);
                    }
                }

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var shareInfo = await _pdfService.GetShareInfoAsync(billNo, baseUrl);

                if (shareInfo == null)
                {
                    return NotFound("Invoice not found");
                }

                return Ok(shareInfo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting share info for invoice {BillNo}", billNo);
                return StatusCode(500, "Failed to get invoice share info");
            }
        }

        /// <summary>
        /// Regenerate invoice PDF (if data changed)
        /// </summary>
        [HttpPost("regenerate/{**billNo}")]
        public async Task<IActionResult> RegeneratePdf(string billNo)
        {
            try
            {
                // Delete existing PDF and regenerate
                await _pdfService.DeletePdfAsync(billNo);
                
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var shareInfo = await _pdfService.GetShareInfoAsync(billNo, baseUrl);

                if (shareInfo == null)
                {
                    return NotFound("Invoice not found");
                }

                return Ok(new
                {
                    Success = true,
                    Message = "Invoice PDF regenerated successfully",
                    PdfUrl = shareInfo.PdfUrl
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid billNo format: {BillNo}", billNo);
                return BadRequest("Invalid invoice number format");
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invoice {BillNo} not found for regeneration", billNo);
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error regenerating PDF for invoice {BillNo}", billNo);
                return StatusCode(500, "Failed to regenerate invoice PDF");
            }
        }

        /// <summary>
        /// Get WhatsApp share URL with customer phone pre-filled
        /// </summary>
        [HttpGet("share/{billNo}/whatsapp/{phone}")]
        public async Task<IActionResult> GetWhatsAppShareUrl(string billNo, string phone)
        {
            try
            {
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var shareInfo = await _pdfService.GetShareInfoAsync(billNo, baseUrl);

                if (shareInfo == null)
                {
                    return NotFound("Invoice not found");
                }

                var cleanPhone = new string(phone.Where(char.IsDigit).ToArray());
                if (!cleanPhone.StartsWith("91") && cleanPhone.Length == 10)
                {
                    cleanPhone = "91" + cleanPhone;
                }

                var encodedMessage = System.Web.HttpUtility.UrlEncode(shareInfo.WhatsAppMessage);
                var whatsAppUrl = $"https://wa.me/{cleanPhone}?text={encodedMessage}";

                return Ok(new
                {
                    WhatsAppUrl = whatsAppUrl,
                    Phone = cleanPhone,
                    Message = shareInfo.WhatsAppMessage,
                    PdfUrl = shareInfo.PdfUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting WhatsApp share URL for invoice {BillNo}", billNo);
                return StatusCode(500, "Failed to generate WhatsApp share URL");
            }
        }

        /// <summary>
        /// Generate a beautiful branded error page for expired/invalid invoice links
        /// </summary>
        private static string GenerateErrorPage(string billNo, string errorReason, string? storeName)
        {
            var companyName = !string.IsNullOrEmpty(storeName) ? storeName : "Our Store";
            var isExpired = errorReason.Contains("expired", StringComparison.OrdinalIgnoreCase);
            var title = isExpired ? "Invoice Link Expired" : "Invalid Invoice Link";
            var icon = isExpired ? "⏰" : "⚠️";
            
            return $@"<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>{title} - {companyName}</title>
    <link href='https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap' rel='stylesheet'>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        body {{
            font-family: 'Inter', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            min-height: 100vh;
            display: flex;
            justify-content: center;
            align-items: center;
            padding: 20px;
        }}
        .card {{
            background: white;
            border-radius: 20px;
            box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.25);
            max-width: 420px;
            width: 100%;
            overflow: hidden;
        }}
        .header {{
            background: linear-gradient(135deg, #1e3a8a 0%, #3b82f6 100%);
            padding: 30px;
            text-align: center;
        }}
        .company-name {{
            color: white;
            font-size: 24px;
            font-weight: 700;
            margin-bottom: 5px;
        }}
        .header-subtitle {{
            color: rgba(255,255,255,0.8);
            font-size: 14px;
        }}
        .content {{
            padding: 40px 30px;
            text-align: center;
        }}
        .icon {{
            font-size: 64px;
            margin-bottom: 20px;
        }}
        .title {{
            color: #1f2937;
            font-size: 22px;
            font-weight: 600;
            margin-bottom: 15px;
        }}
        .message {{
            color: #6b7280;
            font-size: 15px;
            line-height: 1.6;
            margin-bottom: 25px;
        }}
        .invoice-box {{
            background: #f3f4f6;
            border-radius: 12px;
            padding: 20px;
            margin-bottom: 25px;
        }}
        .invoice-label {{
            color: #9ca3af;
            font-size: 12px;
            text-transform: uppercase;
            letter-spacing: 1px;
            margin-bottom: 5px;
        }}
        .invoice-number {{
            color: #1f2937;
            font-size: 20px;
            font-weight: 600;
        }}
        .help-text {{
            color: #9ca3af;
            font-size: 13px;
            line-height: 1.5;
        }}
        .footer {{
            background: #f9fafb;
            padding: 20px 30px;
            text-align: center;
            border-top: 1px solid #e5e7eb;
        }}
        .footer-text {{
            color: #6b7280;
            font-size: 12px;
        }}
        .footer-text a {{
            color: #3b82f6;
            text-decoration: none;
        }}
    </style>
</head>
<body>
    <div class='card'>
        <div class='header'>
            <div class='company-name'>{System.Web.HttpUtility.HtmlEncode(companyName)}</div>
            <div class='header-subtitle'>Invoice Portal</div>
        </div>
        <div class='content'>
            <div class='icon'>{icon}</div>
            <h1 class='title'>{title}</h1>
            <p class='message'>{System.Web.HttpUtility.HtmlEncode(errorReason)}</p>
            <div class='invoice-box'>
                <div class='invoice-label'>Invoice Number</div>
                <div class='invoice-number'>{System.Web.HttpUtility.HtmlEncode(billNo)}</div>
            </div>
            <p class='help-text'>
                Please contact {System.Web.HttpUtility.HtmlEncode(companyName)} to request a new invoice link.
            </p>
        </div>
        <div class='footer'>
            <p class='footer-text'>
                Powered by <a href='#'>Billing Management System</a>
            </p>
        </div>
    </div>
</body>
</html>";
        }

        [HttpPost("bulk-delete")]
        public async Task<IActionResult> BulkDelete([FromBody] BulkDeleteInvoiceDto dto)
        {
            var result = await _posService.BulkDeleteInvoicesAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }
    }
}
