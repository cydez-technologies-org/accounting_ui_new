using BillingManagementSystem.Application.Dtos.A4Template;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/a4-templates")]
    [Authorize]
    public class A4TemplateController(
        ApplicationDbContext db,
        ITenantService tenantService,
        IWebHostEnvironment env,
        A4InvoicePdfService a4PdfService,
        WtsParserService wtsParser) : ControllerBase
    {
        // ════════════════════════════════════════════
        //  GET — Get all A4 templates for a branch
        // ════════════════════════════════════════════
        [HttpGet("{branchId}")]
        public async Task<ActionResult<List<A4TemplateDto>>> GetAll(int branchId)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var templates = await db.A4Templates
                .Where(t => t.StoreId == storeId && t.BranchId == branchId)
                .OrderByDescending(t => t.IsDefault)
                .ThenByDescending(t => t.UpdatedAt)
                .ToListAsync();

            return Ok(templates.Select(MapToDto).ToList());
        }

        // ════════════════════════════════════════════
        //  GET — List all templates with WTS applied
        // ════════════════════════════════════════════
        [HttpGet("wts-list/{branchId}")]
        public async Task<ActionResult> GetWtsList(int branchId)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var templates = await db.A4Templates
                .Where(t => t.StoreId == storeId && t.BranchId == branchId && t.WtsFileName != null)
                .OrderByDescending(t => t.UpdatedAt)
                .Select(t => new
                {
                    t.Id,
                    t.BranchId,
                    TemplateName = t.WtsFileName,
                    t.IsDefault,
                    t.WtsFileName,
                    t.VisibleColumns,
                    t.HeaderSettings,
                    t.FooterSettings,
                    t.UpdatedAt
                })
                .ToListAsync();

            return Ok(templates);
        }

        // ════════════════════════════════════════════
        //  GET by ID
        // ════════════════════════════════════════════
        [HttpGet("detail/{id}")]
        public async Task<ActionResult<A4TemplateDto>> GetById(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = await db.A4Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (template == null)
                return NotFound(new { Message = "A4 template not found." });

            return Ok(MapToDto(template));
        }

        // ════════════════════════════════════════════
        //  POST — Create A4 template (multipart/form-data)
        // ════════════════════════════════════════════
        [HttpPost]
        public async Task<ActionResult<A4TemplateDto>> Create([FromForm] CreateA4TemplateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = new A4Template
            {
                StoreId = storeId.Value,
                BranchId = dto.BranchId,
                TemplateName = dto.TemplateName,
                TermsAndConditions = dto.TermsAndConditions,
                BankAccountName = dto.BankAccountName,
                AccountNo = dto.AccountNo,
                Bank = dto.Bank,
                BankBranch = dto.BankBranch,
                IFSC = dto.IFSC,
                UpiId = dto.UpiId,
                ShowOldBalanceAmount = dto.ShowOldBalanceAmount,
                ShowCurrentBillAmount = dto.ShowCurrentBillAmount,
                ShowTotalAmount = dto.ShowTotalAmount,
                ShowPaidAmount = dto.ShowPaidAmount,
                ShowBalanceAmount = dto.ShowBalanceAmount,
                ShowTransportDetails = dto.ShowTransportDetails,
                CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
            };

            // Handle file uploads
            template.Logo1Url = await SaveFileAsync(dto.Logo1, "logos");
            template.Logo2Url = await SaveFileAsync(dto.Logo2, "logos");
            template.SealImageUrl = await SaveFileAsync(dto.Seal, "seals");
            template.QRCodeImageUrl = await SaveFileAsync(dto.QRCode, "qrcodes");

            // If this is the first template for this branch, set as default
            var hasAny = await db.A4Templates
                .AnyAsync(t => t.StoreId == storeId && t.BranchId == dto.BranchId);
            if (!hasAny)
                template.IsDefault = true;

            db.A4Templates.Add(template);
            await db.SaveChangesAsync();

            return Ok(MapToDto(template));
        }

        // ════════════════════════════════════════════
        //  PUT — Update A4 template (multipart/form-data)
        // ════════════════════════════════════════════
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromForm] UpdateA4TemplateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = await db.A4Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (template == null)
                return NotFound(new { Message = "A4 template not found." });

            template.TemplateName = dto.TemplateName;
            template.TermsAndConditions = dto.TermsAndConditions;
            template.BankAccountName = dto.BankAccountName;
            template.AccountNo = dto.AccountNo;
            template.Bank = dto.Bank;
            template.BankBranch = dto.BankBranch;
            template.IFSC = dto.IFSC;
            template.UpiId = dto.UpiId;
            template.ShowOldBalanceAmount = dto.ShowOldBalanceAmount;
            template.ShowCurrentBillAmount = dto.ShowCurrentBillAmount;
            template.ShowTotalAmount = dto.ShowTotalAmount;
            template.ShowPaidAmount = dto.ShowPaidAmount;
            template.ShowBalanceAmount = dto.ShowBalanceAmount;
            template.ShowTransportDetails = dto.ShowTransportDetails;
            template.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            // Replace logos if new files are provided
            if (dto.Logo1 != null && dto.Logo1.Length > 0)
            {
                DeleteFileIfExists(template.Logo1Url);
                template.Logo1Url = await SaveFileAsync(dto.Logo1, "logos");
            }

            if (dto.Logo2 != null && dto.Logo2.Length > 0)
            {
                DeleteFileIfExists(template.Logo2Url);
                template.Logo2Url = await SaveFileAsync(dto.Logo2, "logos");
            }

            if (dto.Seal != null && dto.Seal.Length > 0)
            {
                DeleteFileIfExists(template.SealImageUrl);
                template.SealImageUrl = await SaveFileAsync(dto.Seal, "seals");
            }

            if (dto.QRCode != null && dto.QRCode.Length > 0)
            {
                DeleteFileIfExists(template.QRCodeImageUrl);
                template.QRCodeImageUrl = await SaveFileAsync(dto.QRCode, "qrcodes");
            }

            await db.SaveChangesAsync();

            return Ok(MapToDto(template));
        }

        // ════════════════════════════════════════════
        //  DELETE — Delete A4 template
        // ════════════════════════════════════════════
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = await db.A4Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (template == null)
                return NotFound(new { Message = "A4 template not found." });

            // Delete uploaded files
            DeleteFileIfExists(template.Logo1Url);
            DeleteFileIfExists(template.Logo2Url);
            DeleteFileIfExists(template.SealImageUrl);
            DeleteFileIfExists(template.QRCodeImageUrl);

            db.A4Templates.Remove(template);
            await db.SaveChangesAsync();

            return Ok(new { Message = "A4 template deleted successfully." });
        }

        // ════════════════════════════════════════════
        //  PUT — Set a template as default
        // ════════════════════════════════════════════
        [HttpPut("{id}/set-default")]
        public async Task<IActionResult> SetDefault(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = await db.A4Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (template == null)
                return NotFound(new { Message = "A4 template not found." });

            // Remove default from all other templates in same branch
            var currentDefaults = await db.A4Templates
                .Where(t => t.StoreId == storeId && t.BranchId == template.BranchId && t.IsDefault)
                .ToListAsync();

            foreach (var d in currentDefaults)
                d.IsDefault = false;

            template.IsDefault = true;
            template.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await db.SaveChangesAsync();

            return Ok(new { Message = $"'{template.TemplateName}' set as default template." });
        }

        // ════════════════════════════════════════════
        //  GET — Download A4 invoice PDF
        // ════════════════════════════════════════════
        [HttpGet("download-invoice")]
        public async Task<IActionResult> DownloadInvoice([FromQuery] string billNo, [FromQuery] string? sizeRatio = null)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var pdfBytes = await a4PdfService.GenerateA4InvoicePdfAsync(billNo, sizeRatio);

            if (pdfBytes == null)
                return NotFound(new { Message = $"Invoice '{billNo}' not found." });

            return File(pdfBytes, "application/pdf", $"Invoice_{billNo}.pdf");
        }

        // ════════════════════════════════════════════
        //  GET — Download A4 quotation PDF
        // ════════════════════════════════════════════
        [HttpGet("download-quotation/{quotationNo}")]
        public async Task<IActionResult> DownloadQuotation(string quotationNo)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var pdfBytes = await a4PdfService.GenerateA4QuotationPdfAsync(quotationNo);

            if (pdfBytes == null)
                return NotFound(new { Message = $"Quotation '{quotationNo}' not found." });

            return File(pdfBytes, "application/pdf", $"Quotation_{quotationNo}.pdf");
        }

        // ════════════════════════════════════════════
        //  GET — Download Room Invoice PDF
        // ════════════════════════════════════════════
        [HttpGet("download-room-invoice/{invoiceNo}")]
        public async Task<IActionResult> DownloadRoomInvoice(string invoiceNo)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var pdfBytes = await a4PdfService.GenerateRoomInvoicePdfAsync(invoiceNo);

            if (pdfBytes == null)
                return NotFound(new { Message = $"Room invoice '{invoiceNo}' not found." });

            return File(pdfBytes, "application/pdf", $"RoomInvoice_{invoiceNo}.pdf");
        }

        // ════════════════════════════════════════════
        //  GET — Download Voucher PDF
        // ════════════════════════════════════════════
        [HttpGet("download-voucher/{voucherId}")]
        public async Task<IActionResult> DownloadVoucher(int voucherId)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var pdfBytes = await a4PdfService.GenerateVoucherPdfAsync(voucherId);

            if (pdfBytes == null)
                return NotFound(new { Message = $"Voucher '{voucherId}' not found." });

            return File(pdfBytes, "application/pdf", $"Voucher_{voucherId}.pdf");
        }

        // ════════════════════════════════════════════
        //  POST — Parse WTS file (preview, nothing saved)
        // ════════════════════════════════════════════
        [HttpPost("parse-wts/{branchId}")]
        public IActionResult ParseWts(int branchId, IFormFile wtsFile)
        {
            if (wtsFile == null || wtsFile.Length == 0)
                return BadRequest(new { Message = "WTS file is required." });

            var ext = Path.GetExtension(wtsFile.FileName).ToLowerInvariant();
            if (ext != ".wts" && ext != ".xml")
                return BadRequest(new { Message = "Only .wts or .xml files are accepted." });

            try
            {
                using var stream = wtsFile.OpenReadStream();
                var result = wtsParser.Parse(stream, wtsFile.FileName);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Message = $"Failed to parse WTS file: {ex.Message}" });
            }
        }

        // ════════════════════════════════════════════
        //  PUT — Apply WTS to existing template
        // ════════════════════════════════════════════
        [HttpPut("{id}/apply-wts")]
        public async Task<IActionResult> ApplyWts(int id, IFormFile wtsFile)
        {
            if (wtsFile == null || wtsFile.Length == 0)
                return BadRequest(new { Message = "WTS file is required." });

            var storeId = tenantService.GetCurrentStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var template = await db.A4Templates
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (template == null)
                return NotFound(new { Message = "A4 template not found." });

            try
            {
                using var stream = wtsFile.OpenReadStream();
                var parsed = wtsParser.Parse(stream, wtsFile.FileName);

                template.WtsFileName = parsed.FileName;
                template.VisibleColumns = JsonSerializer.Serialize(parsed.VisibleColumns);
                template.HeaderSettings = JsonSerializer.Serialize(parsed.HeaderFields);
                template.FooterSettings = JsonSerializer.Serialize(parsed.FooterFields);
                template.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

                await db.SaveChangesAsync();

                return Ok(new
                {
                    Message = $"WTS '{parsed.FileName}' applied to template '{template.TemplateName}'.",
                    ParsedResult = parsed,
                    Template = MapToDto(template)
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Message = $"Failed to parse WTS file: {ex.Message}" });
            }
        }

        // ════════════════════════════════════════════
        //  Helpers
        // ════════════════════════════════════════════
        private static A4TemplateDto MapToDto(A4Template t) => new()
        {
            Id = t.Id,
            StoreId = t.StoreId,
            BranchId = t.BranchId,
            TemplateName = t.TemplateName,
            IsDefault = t.IsDefault,
            Logo1Url = t.Logo1Url,
            Logo2Url = t.Logo2Url,
            TermsAndConditions = t.TermsAndConditions,
            SealImageUrl = t.SealImageUrl,
            BankAccountName = t.BankAccountName,
            AccountNo = t.AccountNo,
            Bank = t.Bank,
            BankBranch = t.BankBranch,
            IFSC = t.IFSC,
            QRCodeImageUrl = t.QRCodeImageUrl,
            UpiId = t.UpiId,
            WtsFileName = t.WtsFileName,
            VisibleColumns = t.VisibleColumns,
            HeaderSettings = t.HeaderSettings,
            FooterSettings = t.FooterSettings,
            ShowOldBalanceAmount = t.ShowOldBalanceAmount,
            ShowCurrentBillAmount = t.ShowCurrentBillAmount,
            ShowTotalAmount = t.ShowTotalAmount,
            ShowPaidAmount = t.ShowPaidAmount,
            ShowBalanceAmount = t.ShowBalanceAmount,
            ShowTransportDetails = t.ShowTransportDetails
        };

        private async Task<string?> SaveFileAsync(IFormFile? file, string subfolder)
        {
            if (file == null || file.Length == 0) return null;

            var uploadsFolder = Path.Combine(env.WebRootPath, "uploads", "a4templates", subfolder);
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            var ext = Path.GetExtension(file.FileName);
            var uniqueName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsFolder, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/uploads/a4templates/{subfolder}/{uniqueName}";
        }

        private void DeleteFileIfExists(string? relativeUrl)
        {
            if (string.IsNullOrEmpty(relativeUrl)) return;

            var fullPath = Path.Combine(env.WebRootPath, relativeUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
        }
    }
}
