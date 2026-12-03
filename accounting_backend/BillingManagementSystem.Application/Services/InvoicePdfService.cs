using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class InvoicePdfService : IInvoicePdfService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly string _invoicesPath;
        private readonly byte[] _tokenSecret;
        private readonly int _shareLinkExpiryDays;

        public InvoicePdfService(ApplicationDbContext db, ITenantService tenantService, Microsoft.Extensions.Configuration.IConfiguration configuration)
        {
            _db = db;
            _tenantService = tenantService;
            _invoicesPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "invoices");
            
            // Read secret from configuration
            var secretKey = configuration["InvoiceSettings:ShareTokenSecret"] ?? "InvoicePdfShareToken2026SecretKey!";
            _tokenSecret = Encoding.UTF8.GetBytes(secretKey);
            _shareLinkExpiryDays = int.TryParse(configuration["InvoiceSettings:ShareLinkExpiryDays"], out var days) ? days : 30;

            // Ensure directory exists
            if (!Directory.Exists(_invoicesPath))
            {
                Directory.CreateDirectory(_invoicesPath);
            }

            // Configure QuestPDF license (Community license is free)
            QuestPDF.Settings.License = LicenseType.Community;

            // Configure fonts for regional language support (Malayalam, Hindi, etc.)
            ConfigureRegionalFonts();
        }

        private static bool _fontConfigured = false;
        private static readonly object _fontLock = new object();

        private static void ConfigureRegionalFonts()
        {
            if (_fontConfigured) return;

            lock (_fontLock)
            {
                if (_fontConfigured) return;

                try
                {
                    // QuestPDF 2024.3+ has automatic font fallback
                    // We need to register fonts that support Indian scripts
                    
                    var fontPaths = GetRegionalFontPaths();

                    foreach (var fontPath in fontPaths)
                    {
                        if (File.Exists(fontPath))
                        {
                            try
                            {
                                using var fontStream = File.OpenRead(fontPath);
                                QuestPDF.Drawing.FontManager.RegisterFont(fontStream);
                            }
                            catch
                            {
                                // Font registration failed, continue with next
                            }
                        }
                    }
                }
                catch
                {
                    // Font configuration failed, will use default fonts
                }

                _fontConfigured = true;
            }
        }

        private static List<string> GetRegionalFontPaths()
        {
            var fontPaths = new List<string>();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var fontsPath = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                
                // Nirmala UI (Windows built-in, supports Indian scripts including Malayalam)
                // Windows uses .ttc (TrueType Collection) for Nirmala
                fontPaths.Add(Path.Combine(fontsPath, "Nirmala.ttc"));
                fontPaths.Add(Path.Combine(fontsPath, "Nirmala.ttf"));
                fontPaths.Add(Path.Combine(fontsPath, "NirmalaB.ttf"));
                
                // Noto Sans fonts (if installed via Google Fonts or manually)
                fontPaths.Add(Path.Combine(fontsPath, "NotoSansMalayalam-Regular.ttf"));
                fontPaths.Add(Path.Combine(fontsPath, "NotoSansMalayalam-VariableFont_wdth,wght.ttf"));
                fontPaths.Add(Path.Combine(fontsPath, "NotoSansDevanagari-Regular.ttf"));
                fontPaths.Add(Path.Combine(fontsPath, "NotoSans-Regular.ttf"));
                
                // Arial Unicode MS (common on Windows with Office)
                fontPaths.Add(Path.Combine(fontsPath, "ARIALUNI.TTF"));
                
                // Manjari (Malayalam font)
                fontPaths.Add(Path.Combine(fontsPath, "Manjari-Regular.ttf"));
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                fontPaths.Add("/usr/share/fonts/truetype/noto/NotoSansMalayalam-Regular.ttf");
                fontPaths.Add("/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf");
                fontPaths.Add("/usr/share/fonts/google-noto/NotoSansMalayalam-Regular.ttf");
                fontPaths.Add("/usr/share/fonts/google-noto/NotoSans-Regular.ttf");
                fontPaths.Add("/usr/share/fonts/truetype/freefont/FreeSans.ttf");
            }

            return fontPaths;
        }

        /// <summary>
        /// Get the absolute path to the logo file
        /// </summary>
        private static string? GetLogoPath(string? storeLogo, string? settingsLogoUrl)
        {
            // Priority: Store logo > Settings logo URL
            var logoPath = !string.IsNullOrEmpty(storeLogo) ? storeLogo : settingsLogoUrl;
            
            if (string.IsNullOrEmpty(logoPath))
                return null;

            // If it's already an absolute path and exists
            if (Path.IsPathRooted(logoPath) && File.Exists(logoPath))
                return logoPath;

            // If it's a relative path or URL path, resolve it to wwwroot
            var wwwrootPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            
            // Remove leading slash and "uploads/" prefix if present
            var relativePath = logoPath.TrimStart('/', '\\');
            if (relativePath.StartsWith("uploads/") || relativePath.StartsWith("uploads\\"))
            {
                relativePath = relativePath.Substring(8);
            }
            
            // Try under uploads folder first (most common)
            var fullPath = Path.Combine(wwwrootPath, "uploads", relativePath);
            if (File.Exists(fullPath))
                return fullPath;

            // Try direct path under wwwroot
            fullPath = Path.Combine(wwwrootPath, logoPath.TrimStart('/', '\\'));
            if (File.Exists(fullPath))
                return fullPath;

            // Try just the filename under uploads
            var fileName = Path.GetFileName(logoPath);
            fullPath = Path.Combine(wwwrootPath, "uploads", fileName);
            if (File.Exists(fullPath))
                return fullPath;

            // Try logos subfolder
            fullPath = Path.Combine(wwwrootPath, "uploads", "logos", fileName);
            if (File.Exists(fullPath))
                return fullPath;

            return null;
        }

        public async Task<byte[]> GeneratePdfAsync(string billNo)
        {
            // Sanitize billNo to prevent path traversal
            var sanitizedBillNo = SanitizeBillNo(billNo);
            
            var saleData = await GetSaleDataAsync(sanitizedBillNo);
            if (saleData == null)
                throw new InvalidOperationException($"Invoice {sanitizedBillNo} not found");

            var receiptSettings = await GetReceiptSettingsAsync(saleData.BranchId);

            var document = CreateInvoiceDocument(saleData, receiptSettings);
            return document.GeneratePdf();
        }

        public async Task<InvoiceShareDto?> GetShareInfoAsync(string billNo, string baseUrl)
        {
            var sanitizedBillNo = SanitizeBillNo(billNo);
            var saleData = await GetSaleDataAsync(sanitizedBillNo);
            if (saleData == null) return null;

            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue) return null;

            // Ensure PDF exists (store in tenant-isolated folder)
            await GetOrCreatePdfPathAsync(sanitizedBillNo);

            // Generate secure token (valid for configured days)
            var tokenExpiry = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(_shareLinkExpiryDays);
            var token = GenerateShareToken(storeId.Value, sanitizedBillNo, tokenExpiry);

            var pdfUrl = $"{baseUrl.TrimEnd('/')}/api/Invoice/pdf/{sanitizedBillNo}?token={token}";
            var storeName = saleData.StoreDetails?.StoreName ?? "Store";
            var total = saleData.Total;
            var date = saleData.BillDates.ToString("dd-MMM-yyyy");
            
            // Determine customer greeting - use name if available, otherwise generic "Customer"
            var isWalkInCustomer = string.IsNullOrWhiteSpace(saleData.CustomerName) || 
                                   saleData.CustomerName.Equals("Walk-in Customer", StringComparison.OrdinalIgnoreCase) ||
                                   saleData.CustomerName.Equals("Walk in Customer", StringComparison.OrdinalIgnoreCase) ||
                                   saleData.CustomerName.Equals("Walkin Customer", StringComparison.OrdinalIgnoreCase) ||
                                   saleData.CustomerName.Equals("Cash Customer", StringComparison.OrdinalIgnoreCase);
            var customerGreeting = isWalkInCustomer ? "Customer" : saleData.CustomerName;

            // Format WhatsApp message - professional customer message
            var whatsAppMessage = $@"Dear {customerGreeting},

Thank you for your recent purchase at *{storeName}*.

Your invoice is now available for download.

Invoice No: {sanitizedBillNo}
Date: {date}
Total Amount: ₹{total:N2}

Click here to view your receipt:
{pdfUrl}

We appreciate your business!

Regards,
{storeName}";

            // SMS message (shorter)
            var smsMessage = $"Dear {customerGreeting}, Thank you for shopping at {storeName}. Invoice: {sanitizedBillNo}, Amount: Rs.{total:N2}. View receipt: {pdfUrl}";

            // WhatsApp intent URL
            var encodedMessage = HttpUtility.UrlEncode(whatsAppMessage);
            var whatsAppUrl = $"whatsapp://send?text={encodedMessage}";

            return new InvoiceShareDto
            {
                PdfUrl = pdfUrl,
                WhatsAppMessage = whatsAppMessage,
                WhatsAppUrl = whatsAppUrl,
                SmsMessage = smsMessage,
                Token = token,
                TokenExpiry = tokenExpiry,
                Summary = new InvoiceShareSummary
                {
                    BillNo = sanitizedBillNo,
                    StoreName = storeName,
                    Date = saleData.BillDates,
                    Total = total,
                    CustomerName = saleData.CustomerName,
                    CustomerPhone = null
                }
            };
        }

        public async Task<string> GetOrCreatePdfPathAsync(string billNo)
        {
            var sanitizedBillNo = SanitizeBillNo(billNo);
            var storeId = _tenantService.GetCurrentStoreId();
            
            // Create tenant-isolated folder
            var storePath = storeId.HasValue 
                ? Path.Combine(_invoicesPath, $"store_{storeId.Value}")
                : _invoicesPath;
            
            if (!Directory.Exists(storePath))
            {
                Directory.CreateDirectory(storePath);
            }

            var filePath = Path.Combine(storePath, $"{GetSafeFileName(sanitizedBillNo)}.pdf");

            if (!File.Exists(filePath))
            {
                var pdfBytes = await GeneratePdfAsync(sanitizedBillNo);
                await File.WriteAllBytesAsync(filePath, pdfBytes);
            }

            return filePath;
        }

        /// <summary>
        /// Delete cached PDF file for regeneration
        /// </summary>
        public Task DeletePdfAsync(string billNo)
        {
            var sanitizedBillNo = SanitizeBillNo(billNo);
            var storeId = _tenantService.GetCurrentStoreId();
            
            var storePath = storeId.HasValue 
                ? Path.Combine(_invoicesPath, $"store_{storeId.Value}")
                : _invoicesPath;
            
            var filePath = Path.Combine(storePath, $"{GetSafeFileName(sanitizedBillNo)}.pdf");

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Get store name by store ID (for error pages)
        /// </summary>
        public async Task<string?> GetStoreNameAsync(int storeId)
        {
            if (storeId <= 0) return null;
            
            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId);
            return store?.StoreName;
        }

        /// <summary>
        /// Get PDF for public access (validates token, bypasses tenant service)
        /// </summary>
        public async Task<byte[]?> GetPdfByTokenAsync(int storeId, string billNo)
        {
            var sanitizedBillNo = SanitizeBillNo(billNo);
            
            // Query without tenant filter, but with explicit storeId
            var sale = await _db.SalesHeaders
                .Where(h => h.StoreId == storeId && h.BillNo == sanitizedBillNo)
                .FirstOrDefaultAsync();

            if (sale == null) return null;

            // Check if PDF exists
            var storePath = Path.Combine(_invoicesPath, $"store_{storeId}");
            var filePath = Path.Combine(storePath, $"{GetSafeFileName(sanitizedBillNo)}.pdf");

            if (File.Exists(filePath))
            {
                return await File.ReadAllBytesAsync(filePath);
            }

            // Generate PDF if not exists
            var saleData = await GetSaleDataByStoreAsync(storeId, sanitizedBillNo);
            if (saleData == null) return null;

            var receiptSettings = await GetReceiptSettingsByStoreAsync(storeId, sale.BranchId);
            var document = CreateInvoiceDocument(saleData, receiptSettings);
            var pdfBytes = document.GeneratePdf();

            // Save to disk
            if (!Directory.Exists(storePath))
            {
                Directory.CreateDirectory(storePath);
            }
            await File.WriteAllBytesAsync(filePath, pdfBytes);

            return pdfBytes;
        }

        /// <summary>
        /// Generate a secure token for PDF sharing
        /// </summary>
        public string GenerateShareToken(int storeId, string billNo, DateTime expiry)
        {
            var payload = new { storeId, billNo, exp = expiry.Ticks };
            var json = JsonSerializer.Serialize(payload);
            var data = Encoding.UTF8.GetBytes(json);

            // Create HMAC signature
            using var hmac = new HMACSHA256(_tokenSecret);
            var signature = hmac.ComputeHash(data);

            // Combine data + signature and encode as base64
            var combined = new byte[data.Length + signature.Length];
            Buffer.BlockCopy(data, 0, combined, 0, data.Length);
            Buffer.BlockCopy(signature, 0, combined, data.Length, signature.Length);

            return Convert.ToBase64String(combined).Replace("+", "-").Replace("/", "_").TrimEnd('=');
        }

        /// <summary>
        /// Validate a share token
        /// Returns: isValid, storeId, billNo, errorReason
        /// </summary>
        public (bool isValid, int storeId, string billNo, string? errorReason) ValidateShareToken(string token)
        {
            try
            {
                // Decode base64
                var paddedToken = token.Replace("-", "+").Replace("_", "/");
                switch (paddedToken.Length % 4)
                {
                    case 2: paddedToken += "=="; break;
                    case 3: paddedToken += "="; break;
                }
                var combined = Convert.FromBase64String(paddedToken);

                // Split data and signature (HMAC-SHA256 = 32 bytes)
                var dataLength = combined.Length - 32;
                if (dataLength <= 0)
                    return (false, 0, "", "Invalid token format");

                var data = new byte[dataLength];
                var signature = new byte[32];
                Buffer.BlockCopy(combined, 0, data, 0, dataLength);
                Buffer.BlockCopy(combined, dataLength, signature, 0, 32);

                // Verify signature
                using var hmac = new HMACSHA256(_tokenSecret);
                var expectedSignature = hmac.ComputeHash(data);
                if (!CryptographicOperations.FixedTimeEquals(signature, expectedSignature))
                    return (false, 0, "", "Invalid token signature");

                // Parse payload
                var json = Encoding.UTF8.GetString(data);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var storeId = root.GetProperty("storeId").GetInt32();
                var billNo = root.GetProperty("billNo").GetString() ?? "";
                var expTicks = root.GetProperty("exp").GetInt64();
                var expiry = new DateTime(expTicks, DateTimeKind.Utc);

                // Check expiry
                if (DateTimeHelper.Now(_tenantService.GetCountryCode()) > expiry)
                {
                    var expiredAgo = DateTimeHelper.Now(_tenantService.GetCountryCode()) - expiry;
                    string expiredMessage;
                    if (expiredAgo.TotalDays >= 1)
                        expiredMessage = $"This invoice link expired {(int)expiredAgo.TotalDays} day(s) ago on {expiry:dd MMM yyyy}";
                    else if (expiredAgo.TotalHours >= 1)
                        expiredMessage = $"This invoice link expired {(int)expiredAgo.TotalHours} hour(s) ago";
                    else
                        expiredMessage = $"This invoice link expired {(int)expiredAgo.TotalMinutes} minute(s) ago";
                    
                    return (false, storeId, billNo, expiredMessage);
                }

                return (true, storeId, billNo, null);
            }
            catch (FormatException)
            {
                return (false, 0, "", "Invalid token format");
            }
            catch (Exception)
            {
                return (false, 0, "", "Unable to validate token");
            }
        }

        /// <summary>
        /// Validate billNo used for database lookups. Invoice numbers can legitimately contain
        /// '/' (e.g. "TP/ET/46-f/1"), so this only trims/validates - it must NOT strip characters,
        /// or the result stops matching the BillNo stored in the database.
        /// </summary>
        private static string SanitizeBillNo(string billNo)
        {
            if (string.IsNullOrWhiteSpace(billNo))
                throw new ArgumentException("BillNo cannot be empty");

            var trimmed = billNo.Trim();

            if (trimmed.Length > 100)
                throw new ArgumentException("Invalid BillNo format");

            return trimmed;
        }

        /// <summary>
        /// Convert a billNo into a filesystem-safe file name for the cached PDF.
        /// Replaces (rather than strips) unsafe/path characters so distinct bill numbers
        /// that only differ by those characters don't collide onto the same file.
        /// </summary>
        private static string GetSafeFileName(string billNo)
        {
            var safe = billNo.Replace("..", "_");
            foreach (var c in new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' })
            {
                safe = safe.Replace(c, '_');
            }
            return safe;
        }

        /// <summary>
        /// Get sale data for a specific store (bypasses tenant filter)
        /// </summary>
        private async Task<SaleDetailsDto?> GetSaleDataByStoreAsync(int storeId, string billNo)
        {
            var sale = await _db.SalesHeaders
                .Where(h => h.StoreId == storeId && h.BillNo == billNo)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Item)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Variant)
                .Include(h => h.PaymentDetails)
                .FirstOrDefaultAsync();

            if (sale == null) return null;

            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId);

            string? branchName = null;
            if (sale.BranchId.HasValue)
            {
                var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == sale.BranchId.Value);
                branchName = branch?.BranchName;
            }

            var customerName = string.Empty;
            if (sale.CustomerId.HasValue)
            {
                var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == sale.CustomerId);
                customerName = customer?.Name ?? string.Empty;
            }
            else if (sale.VendorId.HasValue)
            {
                // POS sale made to a vendor
                var vendor = await _db.Vendors.FirstOrDefaultAsync(v => v.Id == sale.VendorId);
                customerName = vendor?.VendorName ?? string.Empty;
            }

            var items = sale.SalesItems?.Select(i => {
                var baseMrp = i.Item?.MRP ?? 0;
                
                // For Qty variants, apply multiplier to MRP
                decimal mrp;
                if (i.Item?.VariantType == Domain.Enums.VariantType.Qty && i.Multiplier != 1)
                {
                    mrp = Math.Round(baseMrp * i.Multiplier, 2);
                }
                else if (i.Item?.VariantType == Domain.Enums.VariantType.Feature && i.Variant != null)
                {
                    mrp = i.Variant.MRP ?? baseMrp;
                }
                else
                {
                    mrp = baseMrp;
                }
                
                return new SaleItemDetailsDto
                {
                    ItemId = i.ItemId ?? 0,
                    ItemName = i.Item?.ItemName ?? i.CustomItemName ?? string.Empty,
                    RegionalName = i.Item?.RegionalName,
                    HSNCode = i.Item?.HSNCode,
                    Quantity = i.Quantity,
                    MRP = mrp,
                    Rate = i.Rate,
                    Savings = Math.Max(0, (mrp - i.Rate) * i.Quantity),
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    // Variant info
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantName
                };
            }).ToList() ?? new List<SaleItemDetailsDto>();

            return new SaleDetailsDto
            {
                Id = sale.Id,
                BillNo = sale.BillNo ?? string.Empty,
                BillDates = sale.BillDates ?? DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CustomerId = sale.CustomerId,
                CustomerName = customerName,
                BranchId = sale.BranchId,
                BranchName = branchName,
                Subtotal = sale.Subtotal ?? 0,
                Tax = sale.Tax ?? 0,
                Total = sale.Total ?? 0,
                TaxType = sale.TaxType,
                CgstAmount = sale.CgstAmount ?? 0,
                SgstAmount = sale.SgstAmount ?? 0,
                IgstAmount = (sale.TaxType ?? "").Equals("VAT", StringComparison.OrdinalIgnoreCase) ? 0 : (sale.IgstAmount ?? 0),
                VatAmount = (sale.TaxType ?? "").Equals("VAT", StringComparison.OrdinalIgnoreCase) ? (sale.IgstAmount ?? 0) : 0,
                CashGiven = sale.CashGiven,
                BalanceGiven = sale.BalanceGiven,
                TotalInWords = ConvertToWords(sale.Total ?? 0),
                Status = sale.Status,
                PaymentMethod = sale.PaymentMethod ?? "Cash",
                Items = items,
                TotalSavings = items.Sum(i => i.Savings),
                StoreDetails = store != null ? new StoreDetailsDto
                {
                    StoreName = store.StoreName,
                    Logo = store.Logo,
                    Address = store.Address,
                    City = store.City,
                    Phone = store.Phone,
                    Email = store.Email,
                    GSTIN = store.GSTIN
                } : null
            };
        }

        private async Task<ReceiptSettings?> GetReceiptSettingsByStoreAsync(int storeId, int? branchId)
        {
            if (branchId.HasValue)
            {
                var branchSettings = await _db.ReceiptSettings
                    .FirstOrDefaultAsync(r => r.StoreId == storeId && r.BranchId == branchId);
                if (branchSettings != null) return branchSettings;
            }

            return await _db.ReceiptSettings
                .FirstOrDefaultAsync(r => r.StoreId == storeId && r.BranchId == null);
        }

        private async Task<SaleDetailsDto?> GetSaleDataAsync(string billNo)
        {
            var sale = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Item)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Variant)
                .Include(h => h.PaymentDetails)
                .FirstOrDefaultAsync(h => h.BillNo == billNo);

            if (sale == null) return null;

            // Get store details
            var storeId = _tenantService.GetCurrentStoreId();
            var store = storeId.HasValue
                ? await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value)
                : null;

            // Get branch name
            string? branchName = null;
            if (sale.BranchId.HasValue)
            {
                var branch = await _db.Branches
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(b => b.Id == sale.BranchId.Value);
                branchName = branch?.BranchName;
            }

            // Get customer name
            var customerName = string.Empty;
            if (sale.CustomerId.HasValue)
            {
                var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == sale.CustomerId);
                customerName = customer?.Name ?? string.Empty;
            }
            else if (sale.VendorId.HasValue)
            {
                // POS sale made to a vendor
                var vendor = await _db.Vendors.FirstOrDefaultAsync(v => v.Id == sale.VendorId);
                customerName = vendor?.VendorName ?? string.Empty;
            }

            var items = sale.SalesItems?.Select(i => {
                var baseMrp = i.Item?.MRP ?? 0;
                
                // For Qty variants, apply multiplier to MRP
                decimal mrp;
                if (i.Item?.VariantType == Domain.Enums.VariantType.Qty && i.Multiplier != 1)
                {
                    mrp = Math.Round(baseMrp * i.Multiplier, 2);
                }
                else if (i.Item?.VariantType == Domain.Enums.VariantType.Feature && i.Variant != null)
                {
                    mrp = i.Variant.MRP ?? baseMrp;
                }
                else
                {
                    mrp = baseMrp;
                }
                
                return new SaleItemDetailsDto
                {
                    ItemId = i.ItemId ?? 0,
                    ItemName = i.Item?.ItemName ?? i.CustomItemName ?? string.Empty,
                    RegionalName = i.Item?.RegionalName,
                    HSNCode = i.Item?.HSNCode,
                    Quantity = i.Quantity,
                    MRP = mrp,
                    Rate = i.Rate,
                    Savings = Math.Max(0, (mrp - i.Rate) * i.Quantity),
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    // Variant info
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantName
                };
            }).ToList() ?? new List<SaleItemDetailsDto>();

            return new SaleDetailsDto
            {
                Id = sale.Id,
                BillNo = sale.BillNo ?? string.Empty,
                BillDates = sale.BillDates ?? DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CustomerId = sale.CustomerId,
                CustomerName = customerName,
                BranchId = sale.BranchId,
                BranchName = branchName,
                Subtotal = sale.Subtotal ?? 0,
                Tax = sale.Tax ?? 0,
                Total = sale.Total ?? 0,
                TaxType = sale.TaxType,
                CgstAmount = sale.CgstAmount ?? 0,
                SgstAmount = sale.SgstAmount ?? 0,
                IgstAmount = (sale.TaxType ?? "").Equals("VAT", StringComparison.OrdinalIgnoreCase) ? 0 : (sale.IgstAmount ?? 0),
                VatAmount = (sale.TaxType ?? "").Equals("VAT", StringComparison.OrdinalIgnoreCase) ? (sale.IgstAmount ?? 0) : 0,
                CashGiven = sale.CashGiven,
                BalanceGiven = sale.BalanceGiven,
                TotalInWords = ConvertToWords(sale.Total ?? 0),
                Status = sale.Status,
                PaymentMethod = sale.PaymentMethod ?? "Cash",
                Items = items,
                TotalSavings = items.Sum(i => i.Savings),
                StoreDetails = store != null ? new StoreDetailsDto
                {
                    StoreName = store.StoreName,
                    Logo = store.Logo,
                    Address = store.Address,
                    City = store.City,
                    Phone = store.Phone,
                    Email = store.Email,
                    GSTIN = store.GSTIN
                } : null
            };
        }

        private async Task<ReceiptSettings?> GetReceiptSettingsAsync(int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            // Try branch-specific settings first
            if (branchId.HasValue)
            {
                var branchSettings = await _db.ReceiptSettings
                    .FirstOrDefaultAsync(r => r.StoreId == storeId && r.BranchId == branchId);
                if (branchSettings != null) return branchSettings;
            }

            // Fall back to store-level settings
            return await _db.ReceiptSettings
                .FirstOrDefaultAsync(r => r.StoreId == storeId && r.BranchId == null);
        }

        private Document CreateInvoiceDocument(SaleDetailsDto sale, ReceiptSettings? settings)
        {
            settings ??= new ReceiptSettings();
            
            // Define brand color
            var primaryColor = Colors.Blue.Darken2;
            var lightBg = Colors.Grey.Lighten4;

            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    // Always use A4 size for PDF invoices
                    page.Size(PageSizes.A4);
                    page.Margin(15, Unit.Millimetre);

                    // Set default text style
                    page.DefaultTextStyle(x => x.FontSize(10));

                    page.Header().Element(header =>
                    {
                        header.Row(row =>
                        {
                            // Logo on left
                            row.RelativeItem(1).Column(col =>
                            {
                                if (settings.ShowLogo && sale.StoreDetails != null)
                                {
                                    var logoPath = GetLogoPath(sale.StoreDetails.Logo, settings.LogoUrl);
                                    if (!string.IsNullOrEmpty(logoPath) && File.Exists(logoPath))
                                    {
                                        try
                                        {
                                            col.Item().Height(70).Image(logoPath).FitHeight();
                                        }
                                        catch
                                        {
                                            // If logo fails, show store name instead
                                            col.Item().Text(sale.StoreDetails?.StoreName ?? "").Bold().FontSize(20);
                                        }
                                    }
                                    else
                                    {
                                        col.Item().Text(sale.StoreDetails?.StoreName ?? "").Bold().FontSize(20).FontColor(primaryColor);
                                    }
                                }
                                else if (sale.StoreDetails != null)
                                {
                                    col.Item().Text(sale.StoreDetails.StoreName ?? "").Bold().FontSize(20).FontColor(primaryColor);
                                }
                            });

                            // Store details on right
                            row.RelativeItem(1).AlignRight().Column(col =>
                            {
                                if (settings.ShowStoreName && sale.StoreDetails != null)
                                {
                                    col.Item().AlignRight().Text(sale.StoreDetails.StoreName ?? "")
                                        .Bold().FontSize(18).FontColor(primaryColor);
                                }

                                if (settings.ShowStoreAddress && sale.StoreDetails?.Address != null)
                                {
                                    col.Item().AlignRight().Text($"{sale.StoreDetails.Address}").FontSize(9);
                                    col.Item().AlignRight().Text($"{sale.StoreDetails.City}").FontSize(9);
                                }

                                if (settings.ShowStorePhone && sale.StoreDetails?.Phone != null)
                                {
                                    col.Item().AlignRight().Text($"Tel: {sale.StoreDetails.Phone}").FontSize(9);
                                }

                                if (sale.StoreDetails?.Email != null)
                                {
                                    col.Item().AlignRight().Text($"Email: {sale.StoreDetails.Email}").FontSize(9);
                                }

                                if (settings.ShowGstNumber && sale.StoreDetails?.GSTIN != null)
                                {
                                    col.Item().AlignRight().Text($"GSTIN: {sale.StoreDetails.GSTIN}").FontSize(9).Bold();
                                }
                            });
                        });
                    });

                    page.Content().PaddingVertical(10).Column(column =>
                    {
                        // Invoice Title Banner
                        column.Item().Background(primaryColor).Padding(10).Row(row =>
                        {
                            row.RelativeItem().Text("TAX INVOICE").Bold().FontSize(16).FontColor(Colors.White);
                            row.RelativeItem().AlignRight().Text($"# {sale.BillNo}").Bold().FontSize(14).FontColor(Colors.White);
                        });

                        column.Item().PaddingVertical(10);

                        // Invoice Info and Customer Info side by side
                        column.Item().Row(row =>
                        {
                            // Invoice Details (Left)
                            row.RelativeItem().Background(lightBg).Padding(10).Column(col =>
                            {
                                col.Item().Text("Invoice Details").Bold().FontSize(11).FontColor(primaryColor);
                                col.Item().PaddingTop(5);
                                col.Item().Text($"Invoice No: {sale.BillNo}").FontSize(10);
                                col.Item().Text($"Date: {sale.BillDates:dd MMM yyyy}").FontSize(10);
                                col.Item().Text($"Time: {sale.BillDates:hh:mm tt}").FontSize(10);
                            });

                            row.ConstantItem(10); // Spacing

                            // Customer Details (Right)
                            row.RelativeItem().Background(lightBg).Padding(10).Column(col =>
                            {
                                col.Item().Text("Bill To").Bold().FontSize(11).FontColor(primaryColor);
                                col.Item().PaddingTop(5);
                                if (!string.IsNullOrEmpty(sale.CustomerName))
                                {
                                    col.Item().Text(sale.CustomerName).FontSize(10);
                                }
                                else
                                {
                                    col.Item().Text("Walk-in Customer").FontSize(10);
                                }
                                if (!string.IsNullOrEmpty(sale.BranchName))
                                {
                                    col.Item().Text($"Branch: {sale.BranchName}").FontSize(9);
                                }
                            });
                        });

                        column.Item().PaddingVertical(10);

                        // Items Table
                        column.Item().Table(table =>
                        {
                            // Define columns
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(30);    // S.No
                                columns.RelativeColumn(3);     // Item Name
                                columns.ConstantColumn(50);    // Qty
                                columns.ConstantColumn(90);    // Rate
                                columns.ConstantColumn(100);   // Amount
                            });

                            // Table Header
                            table.Header(header =>
                            {
                                header.Cell().Background(primaryColor).Padding(8).Text("S.No").Bold().FontColor(Colors.White).FontSize(10);
                                header.Cell().Background(primaryColor).Padding(8).Text("Description").Bold().FontColor(Colors.White).FontSize(10);
                                header.Cell().Background(primaryColor).Padding(8).AlignCenter().Text("Qty").Bold().FontColor(Colors.White).FontSize(10);
                                header.Cell().Background(primaryColor).Padding(8).AlignRight().Text("Rate (₹)").Bold().FontColor(Colors.White).FontSize(10);
                                header.Cell().Background(primaryColor).Padding(8).AlignRight().Text("Amount (₹)").Bold().FontColor(Colors.White).FontSize(10);
                            });

                            // Table Rows
                            var serialNo = 1;
                            foreach (var item in sale.Items)
                            {
                                var bgColor = serialNo % 2 == 0 ? lightBg : Colors.White;

                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Background(bgColor).Padding(8).Text(serialNo.ToString()).FontSize(10);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Background(bgColor).Padding(8).Text(item.ItemName).FontSize(10);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Background(bgColor).Padding(8).AlignCenter().Text(item.Quantity.ToString()).FontSize(10);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Background(bgColor).Padding(8).AlignRight().Text(item.Rate.ToString("N2")).FontSize(10);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Background(bgColor).Padding(8).AlignRight().Text(item.Amount.ToString("N2")).FontSize(10);

                                serialNo++;
                            }
                        });

                        column.Item().PaddingVertical(10);

                        // Totals Section
                        column.Item().Row(row =>
                        {
                            // Amount in words (Left)
                            row.RelativeItem(2).Column(col =>
                            {
                                if (settings.ShowAmountInWords && !string.IsNullOrEmpty(sale.TotalInWords))
                                {
                                    col.Item().Background(lightBg).Padding(10).Column(wordsCol =>
                                    {
                                        wordsCol.Item().Text("Amount in Words:").Bold().FontSize(9);
                                        wordsCol.Item().Text(sale.TotalInWords).Italic().FontSize(10);
                                    });
                                }

                                // Payment Info
                                col.Item().PaddingTop(10).Background(lightBg).Padding(10).Column(payCol =>
                                {
                                    payCol.Item().Text("Payment Information").Bold().FontSize(10).FontColor(primaryColor);
                                    payCol.Item().PaddingTop(3).Text($"Method: {sale.PaymentMethod}").FontSize(10);

                                    if (settings.ShowCashReceived && sale.CashGiven > 0)
                                    {
                                        payCol.Item().Text($"Cash Received: ₹{sale.CashGiven:N2}").FontSize(10);
                                    }

                                    if (settings.ShowBalanceGiven && sale.BalanceGiven > 0)
                                    {
                                        payCol.Item().Text($"Change Given: ₹{sale.BalanceGiven:N2}").FontSize(10);
                                    }
                                });
                            });

                            row.ConstantItem(10); // Spacing

                            // Totals (Right)
                            row.RelativeItem(1).Border(1).BorderColor(Colors.Grey.Lighten1).Column(totalsCol =>
                            {
                                totalsCol.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Row(r =>
                                {
                                    r.RelativeItem().Text("Subtotal:").FontSize(10);
                                    r.RelativeItem().AlignRight().Text($"₹{sale.Subtotal:N2}").FontSize(10);
                                });

                                if (settings.ShowTaxBreakdown && sale.Tax > 0)
                                {
                                    if (sale.CgstAmount > 0)
                                    {
                                        totalsCol.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Row(r =>
                                        {
                                            r.RelativeItem().Text("CGST:").FontSize(10);
                                            r.RelativeItem().AlignRight().Text($"₹{sale.CgstAmount:N2}").FontSize(10);
                                        });
                                    }
                                    if (sale.SgstAmount > 0)
                                    {
                                        totalsCol.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Row(r =>
                                        {
                                            r.RelativeItem().Text("SGST:").FontSize(10);
                                            r.RelativeItem().AlignRight().Text($"₹{sale.SgstAmount:N2}").FontSize(10);
                                        });
                                    }
                                    if (sale.IgstAmount > 0)
                                    {
                                        totalsCol.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Row(r =>
                                        {
                                            r.RelativeItem().Text("IGST:").FontSize(10);
                                            r.RelativeItem().AlignRight().Text($"₹{sale.IgstAmount:N2}").FontSize(10);
                                        });
                                    }
                                    if (sale.VatAmount > 0)
                                    {
                                        totalsCol.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Row(r =>
                                        {
                                            r.RelativeItem().Text("VAT:").FontSize(10);
                                            r.RelativeItem().AlignRight().Text($"₹{sale.VatAmount:N2}").FontSize(10);
                                        });
                                    }
                                }

                                // Grand Total
                                totalsCol.Item().Background(primaryColor).Padding(10).Row(r =>
                                {
                                    r.RelativeItem().Text("TOTAL:").Bold().FontSize(12).FontColor(Colors.White);
                                    r.RelativeItem().AlignRight().Text($"₹{sale.Total:N2}").Bold().FontSize(12).FontColor(Colors.White);
                                });
                            });
                        });

                        // Savings Banner
                        if (settings.ShowSavings && sale.TotalSavings > 0)
                        {
                            column.Item().PaddingTop(15).Background(Colors.Green.Lighten4).Border(1).BorderColor(Colors.Green.Lighten1).Padding(10).AlignCenter()
                                .Text($"🎉 You Saved ₹{sale.TotalSavings:N2} on this purchase!")
                                .Bold().FontSize(11).FontColor(Colors.Green.Darken2);
                        }
                    });

                    page.Footer().Column(col =>
                    {
                        col.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                        col.Item().PaddingTop(5);

                        // Footer content
                        if (settings.ShowThankYouMessage && !string.IsNullOrEmpty(settings.ThankYouMessage))
                        {
                            col.Item().AlignCenter().Text(settings.ThankYouMessage).Bold().FontSize(11).FontColor(primaryColor);
                        }

                        if (settings.ShowReturnPolicy && !string.IsNullOrEmpty(settings.ReturnPolicyText))
                        {
                            col.Item().PaddingTop(3).AlignCenter().Text(settings.ReturnPolicyText).FontSize(8).FontColor(Colors.Grey.Darken1);
                        }

                        if (!string.IsNullOrEmpty(settings.CustomFooterText))
                        {
                            col.Item().PaddingTop(3).AlignCenter().Text(settings.CustomFooterText).FontSize(8);
                        }

                        col.Item().PaddingTop(5).AlignCenter().Text("This is a computer generated invoice").FontSize(7).FontColor(Colors.Grey.Medium);
                    });
                });
            });
        }

        private static string ConvertToWords(decimal amount)
        {
            var rupees = (long)Math.Floor(amount);
            var paise = (int)((amount - rupees) * 100);

            var result = ConvertNumberToWords(rupees) + " Rupees";
            if (paise > 0)
            {
                result += " and " + ConvertNumberToWords(paise) + " Paise";
            }
            result += " Only";

            return result;
        }

        private static string ConvertNumberToWords(long number)
        {
            if (number == 0) return "Zero";

            var ones = new[] { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
                              "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
                              "Seventeen", "Eighteen", "Nineteen" };
            var tens = new[] { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };

            var words = "";

            if (number >= 10000000)
            {
                words += ConvertNumberToWords(number / 10000000) + " Crore ";
                number %= 10000000;
            }

            if (number >= 100000)
            {
                words += ConvertNumberToWords(number / 100000) + " Lakh ";
                number %= 100000;
            }

            if (number >= 1000)
            {
                words += ConvertNumberToWords(number / 1000) + " Thousand ";
                number %= 1000;
            }

            if (number >= 100)
            {
                words += ConvertNumberToWords(number / 100) + " Hundred ";
                number %= 100;
            }

            if (number > 0)
            {
                if (number < 20)
                    words += ones[number];
                else
                {
                    words += tens[number / 10];
                    if (number % 10 > 0)
                        words += " " + ones[number % 10];
                }
            }

            return words.Trim();
        }
    }
}
