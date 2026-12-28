using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text.Json;

namespace BillingManagementSystem.Application.Services
{
    public class A4InvoicePdfService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public A4InvoicePdfService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
            QuestPDF.Settings.License = LicenseType.Community;
            RegisterArabicFont();
        }

        // Font family bundled for Arabic glyph support (embedded in this assembly, see Fonts/).
        private const string ArabicFontFamily = "Dubai";
        private static bool _arabicFontRegistered;
        private static readonly object _arabicFontLock = new();

        private static void RegisterArabicFont()
        {
            if (_arabicFontRegistered) return;
            lock (_arabicFontLock)
            {
                if (_arabicFontRegistered) return;
                try
                {
                    var assembly = typeof(A4InvoicePdfService).Assembly;
                    foreach (var resourceName in assembly.GetManifestResourceNames())
                    {
                        if (!resourceName.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
                            continue;
                        using var stream = assembly.GetManifestResourceStream(resourceName);
                        if (stream != null)
                            QuestPDF.Drawing.FontManager.RegisterFont(stream);
                    }
                }
                catch
                {
                    // If registration fails, Arabic glyphs may not render; English is unaffected.
                }
                _arabicFontRegistered = true;
            }
        }

        public async Task<byte[]?> GenerateA4InvoicePdfAsync(string billNo, string? sizeRatio = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue) return null;

            // Get sale data
            var sale = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.SalesItems!)
                    .ThenInclude(i => i.Item)
                .Include(h => h.SalesItems!)
                    .ThenInclude(i => i.Variant)
                .Include(h => h.PaymentDetails)
                .FirstOrDefaultAsync(h => h.BillNo == billNo);

            if (sale == null) return null;

            // Get store
            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null) return null;

            // Get branch
            Branch? branch = null;
            if (sale.BranchId.HasValue)
                branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == sale.BranchId.Value);

            // Get customer
            Customer? customer = null;
            if (sale.CustomerId.HasValue)
                customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);

            // Invoice language and bill amount rounding are driven by the branch's GeneralSettings
            string? invoiceLanguage = null;
            bool billAmountRoundOff = false;
            if (sale.BranchId.HasValue)
            {
                var gs = await _db.GeneralSettings
                    .Where(s => s.StoreId == storeId && s.BranchId == sale.BranchId.Value)
                    .Select(s => new { s.InvoiceLanguage, s.BillAmountRoundOff })
                    .FirstOrDefaultAsync();
                invoiceLanguage = gs?.InvoiceLanguage;
                billAmountRoundOff = gs?.BillAmountRoundOff ?? false;
            }

            // Get default A4 template for this branch
            A4Template? template = null;
            if (sale.BranchId.HasValue)
            {
                template = await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == sale.BranchId && t.IsDefault);

                // Fallback: get any template for this branch
                template ??= await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == sale.BranchId);
            }

            var items = sale.SalesItems?.Select((si, idx) => new A4InvoiceItem
            {
                SNo = idx + 1,
                Description = BuildItemDescription(si),
                HSNCode = si.Item?.HSNCode ?? "",
                Quantity = si.Quantity,
                Rate = si.Rate,
                TaxPercent = si.TaxPercent,
                Tax = si.Tax,
                Amount = si.Amount,
                GstType = si.GstType
            }).ToList() ?? new List<A4InvoiceItem>();

            // Compute taxable amounts per item
            foreach (var item in items)
            {
                if (item.GstType == "Inclusive")
                    item.Taxable = item.Amount - item.Tax;
                else
                    item.Taxable = item.Quantity * item.Rate;
            }

            var (previousBalance, currentBalance) = await ComputeCustomerBalancesAsync(sale, customer);

            var data = new A4InvoiceData
            {
                Store = store,
                Branch = branch,
                Customer = customer,
                Sale = sale,
                Template = template,
                Items = items,
                TotalInWords = ConvertToWords(sale.Total ?? 0),
                PreviousBalance = previousBalance,
                CurrentBalance = currentBalance,
                BillAmountRoundOff = billAmountRoundOff,
                Lang = ParseInvoiceLanguage(invoiceLanguage)
            };

            return RenderInvoiceWithFallback(data, ResolvePageSize(sizeRatio));
        }

        // Renders the invoice, degrading gracefully if the content ever overflows the page
        // (e.g. extreme data on A5) so the endpoint returns a PDF instead of a 500.
        private byte[] RenderInvoiceWithFallback(A4InvoiceData data, QuestPDF.Helpers.PageSize requestedSize)
        {
            try
            {
                return BuildDocument(data, requestedSize).GeneratePdf();
            }
            catch (QuestPDF.Drawing.Exceptions.DocumentLayoutException)
            {
                // 1) Retry on A4, which has more vertical room than A5.
                try { return BuildDocument(data, PageSizes.A4).GeneratePdf(); }
                catch (QuestPDF.Drawing.Exceptions.DocumentLayoutException) { }

                // 2) Last resort: English labels (shortest, always fit) on A4.
                data.Lang = InvoiceLanguageMode.English;
                return BuildDocument(data, PageSizes.A4).GeneratePdf();
            }
        }

        // Defaults to A4 when sizeRatio is not "A5".
        private static QuestPDF.Helpers.PageSize ResolvePageSize(string? sizeRatio) =>
            string.Equals(sizeRatio?.Trim(), "A5", StringComparison.OrdinalIgnoreCase)
                ? PageSizes.A5
                : PageSizes.A4;

        // Appends the variant name (e.g. "1pc") to the item name so variants are distinguishable on the invoice.
        private static string BuildItemDescription(SalesItem si)
        {
            var name = si.Item?.ItemName ?? si.CustomItemName ?? "";
            var variantName = !string.IsNullOrWhiteSpace(si.VariantName)
                ? si.VariantName
                : si.Variant?.Name;
            return string.IsNullOrWhiteSpace(variantName) ? name : $"{name} - {variantName}";
        }

        // Previous = customer outstanding before this bill. Current = outstanding, plus the invoice amount for credit sales.
        private async Task<(decimal Previous, decimal Current)> ComputeCustomerBalancesAsync(SalesHeader sale, Customer? customer)        {
            if (customer == null) return (0m, 0m);

            var storeId = _tenantService.GetCurrentStoreId();
            bool isCredit = (sale.PaymentMethod ?? "").Equals("Credit", StringComparison.OrdinalIgnoreCase);
            var invoiceAmount = sale.Total ?? 0m;

            // Debtor ledgers (Asset/Expense) carry a debit balance; creditor ledgers (Liability/Income) a credit balance.
            var category = await _db.Customers
                .Where(c => c.Id == customer.Id)
                .Select(c => c.Ledger != null && c.Ledger.AccountGroup != null
                    ? (Domain.Enums.AccountGroupCategory?)c.Ledger.AccountGroup.Category
                    : null)
                .FirstOrDefaultAsync();

            bool isCreditBalance = category == Domain.Enums.AccountGroupCategory.Liability
                                || category == Domain.Enums.AccountGroupCategory.Income;

            decimal Net(decimal debit, decimal credit) => isCreditBalance ? credit - debit : debit - credit;

            // No ledger configured: fall back to the customer opening balance.
            if (!customer.LedgerId.HasValue)
            {
                var prevFallback = customer.OpeningBalance;
                return (prevFallback, isCredit ? prevFallback + invoiceAmount : prevFallback);
            }

            var ledgerId = customer.LedgerId.Value;

            var baseQuery = _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == ledgerId
                    && jed.JournalEntry!.StoreId == storeId
                    && jed.JournalEntry.ReferenceType != "OpeningBalance");

            // Anchor on this sale's journal entry so only movements before this bill count toward the outstanding.
            var saleEntry = await _db.JournalEntries
                .Where(j => j.ReferenceType == "Sales" && j.ReferenceId == sale.Id && j.StoreId == storeId)
                .Select(j => new { j.Id, j.VoucherDate })
                .FirstOrDefaultAsync();

            decimal previous = customer.OpeningBalance;

            if (saleEntry != null)
            {
                var priorEntries = await baseQuery
                    .Where(jed => jed.JournalEntry!.VoucherDate < saleEntry.VoucherDate
                        || (jed.JournalEntry.VoucherDate == saleEntry.VoucherDate && jed.JournalEntry.Id < saleEntry.Id))
                    .Select(jed => new { jed.DebitAmount, jed.CreditAmount })
                    .ToListAsync();
                foreach (var e in priorEntries)
                    previous += Net(e.DebitAmount, e.CreditAmount);
            }
            else
            {
                var allEntries = await baseQuery
                    .Select(jed => new { jed.DebitAmount, jed.CreditAmount })
                    .ToListAsync();
                foreach (var e in allEntries)
                    previous += Net(e.DebitAmount, e.CreditAmount);
            }

            var current = isCredit ? previous + invoiceAmount : previous;
            return (previous, current);
        }

        private Document BuildDocument(A4InvoiceData data, QuestPDF.Helpers.PageSize pageSize)
        {
            var sale = data.Sale;
            var store = data.Store;
            var branch = data.Branch;
            var customer = data.Customer;
            var template = data.Template;
            var items = data.Items;

            // Rounds bill amounts to the nearest 0.5 when the branch enables BillAmountRoundOff.
            decimal Amt(decimal value) => data.BillAmountRoundOff ? RoundToHalf(value) : value;

            var taxType = sale.TaxType ?? "GST";
            var isSingleTax = taxType == "IGST" || taxType == "VAT"; // single tax column (no CGST/SGST split)

            var lang = data.Lang;

            // Build dynamic column list (WTS-aware)
            var colDefs = BuildColumnDefs(isSingleTax, taxType == "VAT" ? "VAT" : "IGST", lang);
            var wtsVisible = GetVisibleColumns(template);
            if (wtsVisible.Count > 0)
                colDefs = colDefs.Where(c => c.Keys.Any(k => wtsVisible.Contains(k))).ToList();

            // A5 is narrower than A4; scale fixed column widths (and shrink margin/font) so the item table still fits.
            var isA5 = pageSize == PageSizes.A5;
            var pageMarginMm = isA5 ? 6f : 10f;
            var baseFontSize = isA5 ? 8f : 9f;
            if (isA5)
            {
                const float pointsPerMm = 2.83465f;
                var usableA4 = (210f - 2 * 10f) * pointsPerMm;
                var usableA5 = (148f - 2 * pageMarginMm) * pointsPerMm;
                var scale = usableA5 / usableA4;
                colDefs = colDefs
                    .Select(c => c.IsRelative ? c : c with { Width = c.Width * scale })
                    .ToList();
            }

            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(pageSize);
                    page.Margin(pageMarginMm, Unit.Millimetre);
                    // Dubai font covers both Latin and Arabic, so use it as the base font whenever
                    // the invoice needs Arabic; English-only invoices keep Arial.
                    var baseFont = lang == InvoiceLanguageMode.English ? "Arial" : ArabicFontFamily;
                    // Dubai has taller line metrics than Arial; compress line height so the fixed
                    // header/footer still fit the page (critical on A5).
                    page.DefaultTextStyle(x => lang == InvoiceLanguageMode.English
                        ? x.FontSize(baseFontSize).FontFamily(baseFont)
                        : x.FontSize(baseFontSize).FontFamily(baseFont).LineHeight(0.85f));

                    // Arabic-only invoices are laid out right-to-left. Both mode stays LTR (English primary).
                    var isRtl = lang == InvoiceLanguageMode.Arabic;
                    IContainer Dir(IContainer c) => isRtl ? c.ContentFromRightToLeft() : c;

                    // ── HEADER: Store info + TAX INVOICE + Party/Invoice details ──
                    Dir(page.Header()).BorderTop(1).BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // ═══════════════════════════════════════
                        //  HEADER: Logo1 | Store Info | Logo2
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Row(headerRow =>
                        {
                            // Logo 1 (left)
                            headerRow.RelativeItem(1).AlignLeft().AlignMiddle().Column(col =>
                            {
                                var logo1Path = ResolveFilePath(template?.Logo1Url);
                                if (logo1Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo1Path).FitHeight(); }
                                    catch { /* skip */ }
                                }
                            });

                            // Store info (center)
                            headerRow.RelativeItem(3).AlignCenter().PaddingVertical(2).Column(col =>
                            {
                                col.Item().AlignCenter().Text(store.StoreName ?? string.Empty).Bold().FontSize(16);

                                // Address line
                                var addressParts = new List<string>();
                                if (!string.IsNullOrEmpty(branch?.Address ?? store.Address))
                                    addressParts.Add(branch?.Address ?? store.Address!);
                                if (!string.IsNullOrEmpty(branch?.City ?? store.City))
                                    addressParts.Add(branch?.City ?? store.City!);
                                if (!string.IsNullOrEmpty(branch?.Pincode))
                                    addressParts.Add(branch.Pincode);

                                if (addressParts.Count > 0)
                                    col.Item().AlignCenter().Text(string.Join(", ", addressParts)).FontSize(9);

                                if (!string.IsNullOrEmpty(store.Phone))
                                    col.Item().AlignCenter().Text($"{T("Sales", lang)} : {Iso(store.Phone, lang)}").FontSize(9);

                                if (!string.IsNullOrEmpty(store.GSTIN))
                                    col.Item().AlignCenter().Text($"{T("GSTIN", lang)} : {Iso(store.GSTIN, lang)}").FontSize(9);
                            });

                            // Logo 2 (right)
                            headerRow.RelativeItem(1).AlignRight().AlignMiddle().Column(col =>
                            {
                                var logo2Path = ResolveFilePath(template?.Logo2Url);
                                if (logo2Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo2Path).FitHeight(); }
                                    catch { /* skip */ }
                                }
                            });
                        });

                        // ═══════════════════════════════════════
                        //  TAX INVOICE title
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(4).AlignCenter()
                            .Text(T("TAX INVOICE", lang)).Bold().FontSize(13);

                        // ═══════════════════════════════════════
                        //  PARTY + INVOICE DETAILS (two columns)
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(detailRow =>
                        {
                            // Left: Party details (each row bordered)
                            detailRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black).Column(col =>
                            {
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3).Text(text =>
                                {
                                    text.Span(T("Party", lang)).FontSize(9);
                                    text.Span($"        - {Iso(customer?.Name ?? T("Walk-in Customer", lang), lang)}").Bold().FontSize(9);
                                });
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3).Text(text =>
                                {
                                    text.Span(T("GSTIN", lang)).FontSize(9);
                                    text.Span($"       - {Iso(customer?.GSTIN ?? "-", lang)}").FontSize(9);
                                });

                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(2)
                                    .Text($"{T("Party Address", lang)} - {Iso(customer?.Address ?? customer?.Location ?? "", lang)}").FontSize(8);

                                col.Item().PaddingHorizontal(6).PaddingVertical(3).Text($"{T("Party Phone", lang)}   -{Iso(customer?.MobileNumber ?? "", lang)}").FontSize(9);
                            });

                            // Right: Invoice details (each row bordered)
                            detailRow.RelativeItem(1).Column(col =>
                            {
                                InvoiceDetailRowBordered(col, T("Invoice No", lang), $": {Iso(sale.BillNo, lang)}");
                                InvoiceDetailRowBordered(col, T("Invoice Date", lang), $": {Iso(sale.BillDates?.ToString("dd-MMM-yyyy") ?? "-", lang)}");

                                if (IsHeaderFieldVisible(template, "VchTime", true))
                                    InvoiceDetailRowBordered(col, T("Invoice Time", lang), $": {Iso(sale.BillDates?.ToString("hh:mm tt") ?? "-", lang)}");

                                if (IsHeaderFieldVisible(template, "PayMode", true))
                                    InvoiceDetailRowBordered(col, T("Inv Mode", lang), $": {Iso(sale.PaymentMethod ?? "Cash", lang)}");

                                if (IsHeaderFieldVisible(template, "TaxMode", true))
                                {
                                    col.Item().PaddingHorizontal(6).PaddingVertical(3).Row(r =>
                                    {
                                        r.RelativeItem().Text(T("Tax Mode", lang)).FontSize(9);
                                        r.RelativeItem().Text($": {Iso(taxType, lang)}").FontSize(9);
                                    });
                                }
                            });
                        });

                        // ═══════════════════════════════════════
                        //  TRANSPORT DETAILS (optional)
                        // ═══════════════════════════════════════
                        var showTransport = template?.ShowTransportDetails ?? true;
                        var hasTransport = !string.IsNullOrWhiteSpace(sale.TransportMode)
                            || !string.IsNullOrWhiteSpace(sale.VehicleNumber)
                            || !string.IsNullOrWhiteSpace(sale.DeliveryLocation)
                            || sale.DeliveryDate.HasValue;

                        if (showTransport && hasTransport)
                        {
                            mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Column(col =>
                            {
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black)
                                    .PaddingHorizontal(6).PaddingVertical(3)
                                    .Text(T("Transport & Shipping Details", lang)).Bold().FontSize(9);

                                col.Item().Row(tr =>
                                {
                                    tr.RelativeItem(1).BorderRight(0.5f).BorderColor(Colors.Black).Column(c =>
                                    {
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"{T("Transport Mode", lang)} - {Iso(sale.TransportMode ?? "-", lang)}").FontSize(9);
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"{T("Vehicle No", lang)} - {Iso(sale.VehicleNumber ?? "-", lang)}").FontSize(9);
                                    });
                                    tr.RelativeItem(1).Column(c =>
                                    {
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"{T("Delivery Location", lang)} - {Iso(sale.DeliveryLocation ?? "-", lang)}").FontSize(9);
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"{T("Delivery Date", lang)} - {Iso(sale.DeliveryDate?.ToString("dd-MMM-yyyy") ?? "-", lang)}").FontSize(9);
                                    });
                                });
                            });
                        }
                    });

                    // ── CONTENT: Items table + empty space with column grid lines ──
                    Dir(page.Content()).BorderLeft(1).BorderRight(1).BorderColor(Colors.Black).Column(contentCol =>
                    {
                        // Items table (dynamic columns)
                        contentCol.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var col in colDefs)
                                {
                                    if (col.IsRelative)
                                        columns.RelativeColumn(col.Width);
                                    else
                                        columns.ConstantColumn(col.Width);
                                }
                            });

                            table.Header(h =>
                            {
                                foreach (var col in colDefs)
                                {
                                    if (col.Align == "center")
                                        HC(h, col.Header, alignCenter: true);
                                    else if (col.Align == "left")
                                        HC(h, col.Header, false);
                                    else
                                        HC(h, col.Header);
                                }
                            });

                            // Item rows
                            foreach (var item in items)
                            {
                                foreach (var col in colDefs)
                                {
                                    var value = GetCellValue(item, col.Keys[0]);
                                    if (col.Align == "center")
                                        BCC(table, value);
                                    else if (col.Align == "left")
                                        BC(table, value, false);
                                    else
                                        BC(table, value);
                                }
                            }
                        });

                        // Fill remaining content area with column grid lines
                        contentCol.Item().Extend().Row(gridRow =>
                        {
                            for (int i = 0; i < colDefs.Count; i++)
                            {
                                var col = colDefs[i];
                                var isLast = i == colDefs.Count - 1;

                                if (col.IsRelative)
                                {
                                    var item = gridRow.RelativeItem(col.Width);
                                    if (!isLast) item.BorderRight(0.5f).BorderColor(Colors.Black);
                                }
                                else
                                {
                                    var item = gridRow.ConstantItem(col.Width);
                                    if (!isLast) item.BorderRight(0.5f).BorderColor(Colors.Black);
                                }
                            }
                        });
                    });

                    // ── FOOTER: Totals, TnC, Bank, Signature (pinned to page bottom) ──
                    Dir(page.Footer()).BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // ═══════════════════════════════════════
                        //  ITEM COUNT + TOTAL ROW (dynamic)
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderTop(1).BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(4).Row(r =>
                        {
                            foreach (var col in colDefs)
                            {
                                var primaryKey = col.Keys[0];
                                if (primaryKey == "Qty")
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width).AlignCenter().Text(items.Count.ToString()).FontSize(9);
                                    else
                                        r.ConstantItem(col.Width).AlignCenter().Text(items.Count.ToString()).FontSize(9);
                                }
                                else if (primaryKey == "Total")
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width).AlignRight().PaddingRight(3).Text((sale.Total ?? 0).ToString("N2")).Bold().FontSize(10);
                                    else
                                        r.ConstantItem(col.Width).AlignRight().PaddingRight(3).Text((sale.Total ?? 0).ToString("N2")).Bold().FontSize(10);
                                }
                                else
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width);
                                    else
                                        r.ConstantItem(col.Width);
                                }
                            }
                        });

                        // ═══════════════════════════════════════
                        //  AMOUNT IN WORDS
                        // ═══════════════════════════════════════
                        if (IsFooterFieldVisible(template, "Inwords", true))
                        {
                            mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(4)
                                .Text($"{data.TotalInWords}").Bold().FontSize(9);
                        }

                        // ═══════════════════════════════════════
                        //  BALANCE + TAX SUMMARY + BILL AMOUNT
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(summaryRow =>
                        {
                            // Left: Previous & Current Balance
                            if (IsFooterFieldVisible(template, "PreviousBalance", true))
                            {
                                summaryRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black)
                                    .PaddingHorizontal(8).PaddingVertical(4).Column(col =>
                                {
                                    col.Item().Text(text =>
                                    {
                                        text.Span($"{T("Previous Balance", lang)} : ").Bold().FontSize(9);
                                        text.Span(Amt(data.PreviousBalance).ToString("N2")).FontSize(9);
                                    });
                                });
                            }

                            if (IsFooterFieldVisible(template, "CurrentBalance", true))
                            {
                                summaryRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black)
                                    .PaddingHorizontal(8).PaddingVertical(4).Column(col =>
                                {
                                    col.Item().Text(text =>
                                    {
                                        text.Span($"{T("Current Balance", lang)}  : ").Bold().FontSize(9);
                                        text.Span(Amt(data.CurrentBalance).ToString("N2")).FontSize(9);
                                    });
                                });
                            }

                            // Right: Tax summary
                            summaryRow.RelativeItem(1).PaddingHorizontal(8).PaddingVertical(4).Column(col =>
                            {
                                var totalTaxable = items.Sum(i => i.Taxable);
                                var totalTax = sale.Tax ?? 0;

                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().AlignRight().Text($"{T("Total Taxable", lang)} : ").FontSize(9);
                                    r.ConstantItem(70).AlignRight().Text(totalTaxable.ToString("N2")).FontSize(9);
                                });
                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().AlignRight().Text($"{T("Total Tax", lang)} : ").FontSize(9);
                                    r.ConstantItem(70).AlignRight().Text(totalTax.ToString("N2")).FontSize(9);
                                });
                            });
                        });

                        // ═══════════════════════════════════════
                        //  TnC (left) + BILL AMOUNT (right) — side by side
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(tncBillRow =>
                        {
                            // Left: Terms & Conditions
                            tncBillRow.RelativeItem(3).BorderRight(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(5).Column(col =>
                            {
                                if (IsFooterFieldVisible(template, "Remarks", true)
                                    && !string.IsNullOrEmpty(template?.TermsAndConditions))
                                {
                                    col.Item().Text(text =>
                                    {
                                        text.Span($"{T("TnC", lang)}: ").Bold().FontSize(7);
                                        text.Span(template.TermsAndConditions).Bold().FontSize(7);
                                    });
                                }
                            });

                            // Right: Bill amount summary (toggleable lines)
                            tncBillRow.RelativeItem(2).PaddingHorizontal(10).PaddingVertical(6)
                                .AlignRight().AlignMiddle().Column(col =>
                            {
                                var oldBalance = data.PreviousBalance;
                                var currentBill = sale.Total ?? 0m;
                                var totalAmount = oldBalance + currentBill;
                                var paidAmount = sale.PaidAmount;
                                var balanceAmount = totalAmount - paidAmount;

                                if (template?.ShowOldBalanceAmount ?? true)
                                    col.Item().AlignRight().Text($"{T("Old Balance Amount", lang)} : {Amt(oldBalance):N2}").FontSize(10);
                                // Service charge is already included in Total (Current Bill Amount); shown for reference
                                if (sale.ServiceCharge > 0m)
                                    col.Item().AlignRight().Text($"{T("Service Charge", lang)} : {sale.ServiceCharge:N2}").FontSize(10);
                                if (template?.ShowCurrentBillAmount ?? true)
                                    col.Item().AlignRight().Text($"{T("Current Bill Amount", lang)} : {Amt(currentBill):N2}").FontSize(10);
                                if (template?.ShowTotalAmount ?? true)
                                    col.Item().AlignRight().Text($"{T("Total Amount", lang)} : {Amt(totalAmount):N2}").Bold().FontSize(12);
                                if (template?.ShowPaidAmount ?? true)
                                    col.Item().AlignRight().Text($"{T("Paid Amount", lang)} : {Amt(paidAmount):N2}").FontSize(10);
                                if (template?.ShowBalanceAmount ?? true)
                                    col.Item().AlignRight().Text($"{T("Balance Amount", lang)} : {Amt(balanceAmount):N2}").Bold().FontSize(12);
                            });
                        });

                        // ═══════════════════════════════════════
                        //  BANK DETAILS + SEAL / SIGNATURE
                        // ═══════════════════════════════════════
                        mainCol.Item().Row(footerRow =>
                        {
                            // Left (40%): Bank Account Details
                            footerRow.RelativeItem(4).BorderRight(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(6).Column(col =>
                            {
                                if (IsFooterFieldVisible(template, "BankDetails", true)
                                    && !string.IsNullOrEmpty(template?.BankAccountName))
                                {
                                    col.Item().Text($":::::::::: {T("Bank Account Details", lang)} ::::::::::").Bold().FontSize(8);
                                    col.Item().PaddingTop(4);
                                    col.Item().Text($"{T("ACC  NAME", lang)} :{template.BankAccountName}").FontSize(8);
                                    col.Item().Text($"{T("ACCOUNT NO", lang)} : {template.AccountNo}").FontSize(8);
                                    col.Item().Text($"{T("BANK", lang)}       : {template.Bank}").FontSize(8);
                                    col.Item().Text($"{T("BRANCH", lang)}  : {template.BankBranch}").FontSize(8);
                                    col.Item().Text($"{T("IFSC", lang)}       : {template.IFSC}").FontSize(8);
                                    if (!string.IsNullOrEmpty(template.UpiId))
                                        col.Item().Text($"{T("UPI ID", lang)}     : {template.UpiId}").FontSize(8);
                                }
                            });

                            // Center (20%): QR Code
                            footerRow.RelativeItem(2).BorderRight(1).BorderColor(Colors.Black)
                                .AlignCenter().AlignMiddle().Padding(6).Column(col =>
                            {
                                var qrPath = ResolveFilePath(template?.QRCodeImageUrl);
                                if (qrPath != null)
                                {
                                    try
                                    {
                                        col.Item().AlignCenter().Height(80).Image(qrPath).FitHeight();
                                    }
                                    catch { /* skip */ }
                                }
                            });

                            // Right (40%): FOR STORE NAME + Seal + Signature
                            footerRow.RelativeItem(4).PaddingHorizontal(8).PaddingVertical(6).Column(col =>
                            {
                                col.Item().AlignCenter().Text($"{T("FOR", lang)} {(store.StoreName ?? string.Empty).ToUpper()}").Bold().FontSize(9);

                                var sealPath = ResolveFilePath(template?.SealImageUrl);
                                if (sealPath != null)
                                {
                                    try
                                    {
                                        col.Item().PaddingTop(5).AlignCenter().Height(55).Image(sealPath).FitHeight();
                                    }
                                    catch { /* skip */ }
                                }
                                else
                                {
                                    col.Item().PaddingTop(30); // space for manual stamp
                                }

                                col.Item().PaddingTop(5).AlignCenter().Text(T("Authorised Signature", lang)).FontSize(8);
                            });
                        });
                    });
                });
            });
        }

        // ═══════════════════════════════════════
        //  Table cell helpers
        // ═══════════════════════════════════════

        /// <summary>Header Cell</summary>
        private static void HC(TableCellDescriptor h, string text, bool alignRight = true, bool alignCenter = false)
        {
            var cell = h.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(3);
            if (alignCenter)
                cell.AlignCenter().Text(text).Bold().FontSize(8);
            else if (alignRight)
                cell.AlignRight().Text(text).Bold().FontSize(8);
            else
                cell.Text(text).Bold().FontSize(8);
        }

        /// <summary>Body Cell</summary>
        private static void BC(TableDescriptor table, string text, bool alignRight = true)
        {
            var cell = table.Cell().BorderLeft(0.5f).BorderRight(0.5f).BorderColor(Colors.Black).Padding(3);
            if (alignRight)
                cell.AlignRight().Text(text).FontSize(8);
            else
                cell.Text(text).FontSize(8);
        }

        /// <summary>Body Cell Center-aligned</summary>
        private static void BCC(TableDescriptor table, string text)
        {
            table.Cell().BorderLeft(0.5f).BorderRight(0.5f).BorderColor(Colors.Black).Padding(3)
                .AlignCenter().Text(text).FontSize(8);
        }

        /// <summary>Invoice detail label:value row with bottom border</summary>
        private static void InvoiceDetailRowBordered(ColumnDescriptor col, string label, string value)
        {
            col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3).Row(r =>
            {
                r.RelativeItem().Text(label).FontSize(9);
                r.RelativeItem().Text(value).FontSize(9);
            });
        }

        // ═══════════════════════════════════════
        //  ROOM INVOICE PDF GENERATION
        // ═══════════════════════════════════════

        public async Task<byte[]?> GenerateRoomInvoicePdfAsync(string invoiceNo)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue) return null;

            var checkIn = await _db.GuestCheckIns
                .Include(c => c.Room).ThenInclude(r => r!.RoomType)
                .Include(c => c.Branch)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .Where(c => c.StoreId == storeId && c.InvoiceNo == invoiceNo)
                .FirstOrDefaultAsync();

            if (checkIn == null) return null;

            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null) return null;

            var branch = checkIn.Branch;

            // Get KOT bills
            var kots = await _db.KotHeaders
                .Include(k => k.KotItems).ThenInclude(ki => ki.Item)
                .Where(k => k.GuestCheckInId == checkIn.Id && k.Status != Domain.Enums.KotStatus.Cancelled)
                .OrderBy(k => k.CreatedAt)
                .ToListAsync();

            var totalKotAmount = kots.Sum(k => k.Total);
            var advancePaid = checkIn.Payments.Where(p => p.PaymentType == "Advance").Sum(p => p.Amount);
            var checkoutPaid = checkIn.Payments.Where(p => p.PaymentType == "Checkout").Sum(p => p.Amount);
            var grandTotal = checkIn.TotalAmount + totalKotAmount;
            var totalPaid = checkIn.Payments.Sum(p => p.Amount);
            var balance = grandTotal - totalPaid;
            if (balance < 0) balance = 0;

            // Get A4 template for logo/branding
            A4Template? template = null;
            if (checkIn.BranchId.HasValue)
            {
                template = await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == checkIn.BranchId && t.IsDefault);
                template ??= await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == checkIn.BranchId);
            }

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(10, Unit.Millimetre);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

                    page.Header().BorderTop(1).BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // Store header
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Row(headerRow =>
                        {
                            headerRow.RelativeItem(1).AlignLeft().AlignMiddle().Column(col =>
                            {
                                var logo1Path = ResolveFilePath(template?.Logo1Url);
                                if (logo1Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo1Path).FitHeight(); }
                                    catch { }
                                }
                            });

                            headerRow.RelativeItem(3).AlignCenter().PaddingVertical(2).Column(col =>
                            {
                                col.Item().AlignCenter().Text(store.StoreName).Bold().FontSize(16);
                                var addressParts = new List<string>();
                                if (!string.IsNullOrEmpty(branch?.Address ?? store.Address))
                                    addressParts.Add(branch?.Address ?? store.Address!);
                                if (!string.IsNullOrEmpty(branch?.City ?? store.City))
                                    addressParts.Add(branch?.City ?? store.City!);
                                if (!string.IsNullOrEmpty(branch?.Pincode))
                                    addressParts.Add(branch.Pincode);
                                if (addressParts.Count > 0)
                                    col.Item().AlignCenter().Text(string.Join(", ", addressParts)).FontSize(9);
                                if (!string.IsNullOrEmpty(store.Phone))
                                    col.Item().AlignCenter().Text($"Phone : {store.Phone}").FontSize(9);
                                if (!string.IsNullOrEmpty(store.GSTIN))
                                    col.Item().AlignCenter().Text($"GSTIN : {store.GSTIN}").FontSize(9);
                            });

                            headerRow.RelativeItem(1).AlignRight().AlignMiddle().Column(col =>
                            {
                                var logo2Path = ResolveFilePath(template?.Logo2Url);
                                if (logo2Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo2Path).FitHeight(); }
                                    catch { }
                                }
                            });
                        });

                        // Title
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(4).AlignCenter()
                            .Text("ROOM INVOICE").Bold().FontSize(13);

                        // Guest + Invoice details
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(detailRow =>
                        {
                            detailRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                            {
                                col.Item().Text("Guest Details").Bold().FontSize(10);
                                col.Item().PaddingTop(3).Text($"Name : {checkIn.GuestName}").FontSize(9);
                                col.Item().Text($"Phone : {checkIn.GuestPhone}").FontSize(9);
                                if (!string.IsNullOrEmpty(checkIn.GuestAddress))
                                    col.Item().Text($"Address : {checkIn.GuestAddress}").FontSize(9);
                                if (!string.IsNullOrEmpty(checkIn.IdProofType))
                                    col.Item().Text($"ID Proof : {checkIn.IdProofType} - {checkIn.IdProofNumber}").FontSize(9);
                                col.Item().Text($"Guests : {checkIn.NumberOfGuests}").FontSize(9);
                            });

                            detailRow.RelativeItem(1).Padding(6).Column(col =>
                            {
                                col.Item().Text("Invoice Details").Bold().FontSize(10);
                                col.Item().PaddingTop(3).Text($"Invoice No : {checkIn.InvoiceNo}").FontSize(9);
                                col.Item().Text($"Check-In No : {checkIn.CheckInNo}").FontSize(9);
                                col.Item().Text($"Room : {checkIn.Room?.RoomNo} ({checkIn.Room?.RoomType?.Name})").FontSize(9);
                                col.Item().Text($"Booking Type : {checkIn.BookingType}").FontSize(9);
                                col.Item().Text($"Check-In : {checkIn.CheckInDate:dd/MM/yyyy hh:mm tt}").FontSize(9);
                                col.Item().Text($"Expected Out : {checkIn.ExpectedCheckOutDate:dd/MM/yyyy hh:mm tt}").FontSize(9);
                                if (checkIn.ActualCheckOutDate.HasValue)
                                    col.Item().Text($"Actual Out : {checkIn.ActualCheckOutDate.Value:dd/MM/yyyy hh:mm tt}").FontSize(9);
                                col.Item().Text($"Status : {checkIn.Status}").FontSize(9);
                            });
                        });
                    });

                    // Content
                    page.Content().BorderLeft(1).BorderRight(1).BorderColor(Colors.Black).Column(contentCol =>
                    {
                        // Room Charges
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                        {
                            col.Item().Text("Room Charges").Bold().FontSize(11);
                            col.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(c =>
                                {
                                    c.RelativeColumn(3);
                                    c.RelativeColumn(2);
                                    c.RelativeColumn(2);
                                    c.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Room").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Rate").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text(checkIn.BookingType == "Hour" ? "Hours" : "Nights").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Amount").Bold().FontSize(9);
                                });

                                int duration;
                                if (checkIn.BookingType == "Hour")
                                    duration = (int)Math.Ceiling((checkIn.ExpectedCheckOutDate - checkIn.CheckInDate).TotalHours);
                                else
                                    duration = (checkIn.ExpectedCheckOutDate.Date - checkIn.CheckInDate.Date).Days;
                                if (duration <= 0) duration = 1;

                                table.Cell().Padding(3).Text($"{checkIn.Room?.RoomNo} - {checkIn.Room?.RoomType?.Name}").FontSize(9);
                                table.Cell().Padding(3).AlignRight().Text($"₹{checkIn.RoomRate:N2}").FontSize(9);
                                table.Cell().Padding(3).AlignRight().Text(duration.ToString()).FontSize(9);
                                table.Cell().Padding(3).AlignRight().Text($"₹{checkIn.TotalAmount:N2}").FontSize(9);
                            });
                        });

                        // KOT / Food Orders
                        if (kots.Any())
                        {
                            contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                            {
                                col.Item().Text("Food / Service Orders").Bold().FontSize(11);
                                col.Item().PaddingTop(4).Table(table =>
                                {
                                    table.ColumnsDefinition(c =>
                                    {
                                        c.RelativeColumn(1);
                                        c.RelativeColumn(3);
                                        c.RelativeColumn(1);
                                        c.RelativeColumn(1);
                                        c.RelativeColumn(1.5f);
                                    });

                                    table.Header(header =>
                                    {
                                        header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("KOT").Bold().FontSize(9);
                                        header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Item").Bold().FontSize(9);
                                        header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Qty").Bold().FontSize(9);
                                        header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Rate").Bold().FontSize(9);
                                        header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Amount").Bold().FontSize(9);
                                    });

                                    foreach (var kot in kots)
                                    {
                                        var items = kot.KotItems.Where(i => i.Status != Domain.Enums.KotItemStatus.Cancelled).ToList();
                                        foreach (var item in items)
                                        {
                                            table.Cell().Padding(3).Text(kot.KotNo).FontSize(8);
                                            table.Cell().Padding(3).Text(item.Item?.ItemName ?? "").FontSize(8);
                                            table.Cell().Padding(3).AlignRight().Text(item.Quantity.ToString("N0")).FontSize(8);
                                            table.Cell().Padding(3).AlignRight().Text($"₹{item.Rate:N2}").FontSize(8);
                                            table.Cell().Padding(3).AlignRight().Text($"₹{item.Amount:N2}").FontSize(8);
                                        }
                                    }
                                });
                                col.Item().PaddingTop(2).AlignRight().Text($"Total Food / Service : ₹{totalKotAmount:N2}").Bold().FontSize(9);
                            });
                        }

                        // Payment History
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                        {
                            col.Item().Text("Payment History").Bold().FontSize(11);
                            col.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(c =>
                                {
                                    c.RelativeColumn(2);
                                    c.RelativeColumn(2);
                                    c.RelativeColumn(2);
                                    c.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Date").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Type").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Method").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Amount").Bold().FontSize(9);
                                });

                                foreach (var payment in checkIn.Payments.OrderBy(p => p.PaidAt))
                                {
                                    table.Cell().Padding(3).Text(payment.PaidAt.ToString("dd/MM/yyyy hh:mm tt")).FontSize(8);
                                    table.Cell().Padding(3).Text(payment.PaymentType).FontSize(8);
                                    table.Cell().Padding(3).Text(payment.PaymentMethod).FontSize(8);
                                    table.Cell().Padding(3).AlignRight().Text($"₹{payment.Amount:N2}").FontSize(8);
                                }
                            });
                        });

                        // Summary
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Column(col =>
                        {
                            col.Item().AlignRight().Text($"Room Total : ₹{checkIn.TotalAmount:N2}").FontSize(10);
                            if (totalKotAmount > 0)
                                col.Item().AlignRight().Text($"Food / Service Total : ₹{totalKotAmount:N2}").FontSize(10);
                            col.Item().AlignRight().Text($"Grand Total : ₹{grandTotal:N2}").Bold().FontSize(12);
                            col.Item().PaddingTop(4).AlignRight().Text($"Advance Paid : ₹{advancePaid:N2}").FontSize(10);
                            if (checkoutPaid > 0)
                                col.Item().AlignRight().Text($"Checkout Paid : ₹{checkoutPaid:N2}").FontSize(10);
                            col.Item().AlignRight().Text($"Balance Due : ₹{balance:N2}").Bold().FontSize(10);
                            col.Item().PaddingTop(4).Text(ConvertToWords(grandTotal)).Italic().FontSize(9);
                        });

                        // Notes
                        if (!string.IsNullOrEmpty(checkIn.Notes))
                        {
                            contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                            {
                                col.Item().Text("Notes").Bold().FontSize(9);
                                col.Item().Text(checkIn.Notes).FontSize(9);
                            });
                        }
                    });

                    // Footer
                    page.Footer().BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black)
                        .Padding(8).AlignCenter()
                        .Text("Thank you for your stay!").FontSize(10).Italic();
                });
            });

            return document.GeneratePdf();
        }

        // ═══════════════════════════════════════
        //  Voucher (Payment / Receipt) PDF
        // ═══════════════════════════════════════
        public async Task<byte[]?> GenerateVoucherPdfAsync(int voucherId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue) return null;

            // Try ReceiptVoucher first, then PaymentVoucher
            string voucherType;
            string voucherNo;
            DateTime voucherDate;
            string paymentMethod;
            string transactionType;
            int branchId;
            string branchName;
            string paymentLedgerName;
            decimal totalAmount;
            string? remarks;
            DateTime createdDate;
            List<(int EntryId, int LedgerId, string LedgerName, string? Narration, decimal Amount)> entries;

            var rv = await _db.ReceiptVouchers
                .Include(r => r.Branch)
                .Include(r => r.PaymentLedger)
                .Include(r => r.Entries).ThenInclude(e => e.Ledger)
                .FirstOrDefaultAsync(r => r.ReceiptVoucherId == voucherId
                    && r.StoreId == storeId.Value);

            if (rv != null)
            {
                voucherType = "RECEIPT VOUCHER";
                voucherNo = rv.VoucherNo;
                voucherDate = rv.VoucherDate;
                paymentMethod = rv.PaymentMethod;
                transactionType = rv.TransactionType;
                branchId = rv.BranchId;
                branchName = rv.Branch?.BranchName ?? string.Empty;
                paymentLedgerName = rv.PaymentLedger?.Title ?? string.Empty;
                totalAmount = rv.TotalAmount;
                remarks = rv.Remarks;
                createdDate = rv.CreatedDate;
                entries = rv.Entries.Select(e => (e.ReceiptVoucherEntryId, e.LedgerId, e.Ledger?.Title ?? string.Empty, e.Narration, e.Amount)).ToList();
            }
            else
            {
                var pv = await _db.PaymentVouchers
                    .Include(p => p.Branch)
                    .Include(p => p.PaymentLedger)
                    .Include(p => p.Entries).ThenInclude(e => e.Ledger)
                    .FirstOrDefaultAsync(p => p.PaymentVoucherId == voucherId
                        && p.StoreId == storeId.Value);

                if (pv == null) return null;

                voucherType = "PAYMENT VOUCHER";
                voucherNo = pv.VoucherNo;
                voucherDate = pv.VoucherDate;
                paymentMethod = pv.PaymentMethod;
                transactionType = pv.TransactionType;
                branchId = pv.BranchId;
                branchName = pv.Branch?.BranchName ?? string.Empty;
                paymentLedgerName = pv.PaymentLedger?.Title ?? string.Empty;
                totalAmount = pv.TotalAmount;
                remarks = pv.Remarks;
                createdDate = pv.CreatedDate;
                entries = pv.Entries.Select(e => (e.PaymentVoucherEntryId, e.LedgerId, e.Ledger?.Title ?? string.Empty, e.Narration, e.Amount)).ToList();
            }

            // Outstanding balance per entry ledger
            var ledgerIds = entries.Select(e => e.LedgerId).Distinct().ToList();
            var ledgerBalances = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => ledgerIds.Contains(jed.LedgerId)
                    && jed.JournalEntry!.StoreId == storeId)
                .GroupBy(jed => jed.LedgerId)
                .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

            var outstandingBalance = ledgerIds
                .Where(id => ledgerBalances.ContainsKey(id))
                .Sum(id => ledgerBalances[id]);

            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null) return null;

            var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == branchId);

            // Get A4 template for logo/branding
            A4Template? template = await _db.A4Templates
                .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == branchId && t.IsDefault);
            template ??= await _db.A4Templates
                .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == branchId);

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(10, Unit.Millimetre);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

                    // ── HEADER ──
                    page.Header().BorderTop(1).BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // Store header with logos
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Row(headerRow =>
                        {
                            headerRow.RelativeItem(1).AlignLeft().AlignMiddle().Column(col =>
                            {
                                var logo1Path = ResolveFilePath(template?.Logo1Url);
                                if (logo1Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo1Path).FitHeight(); }
                                    catch { }
                                }
                            });

                            headerRow.RelativeItem(3).AlignCenter().PaddingVertical(2).Column(col =>
                            {
                                col.Item().AlignCenter().Text(store.StoreName).Bold().FontSize(16);
                                var addressParts = new List<string>();
                                if (!string.IsNullOrEmpty(branch?.Address ?? store.Address))
                                    addressParts.Add(branch?.Address ?? store.Address!);
                                if (!string.IsNullOrEmpty(branch?.City ?? store.City))
                                    addressParts.Add(branch?.City ?? store.City!);
                                if (!string.IsNullOrEmpty(branch?.Pincode))
                                    addressParts.Add(branch.Pincode);
                                if (addressParts.Count > 0)
                                    col.Item().AlignCenter().Text(string.Join(", ", addressParts)).FontSize(9);
                                if (!string.IsNullOrEmpty(store.Phone))
                                    col.Item().AlignCenter().Text($"Phone : {store.Phone}").FontSize(9);
                                if (!string.IsNullOrEmpty(store.GSTIN))
                                    col.Item().AlignCenter().Text($"GSTIN : {store.GSTIN}").FontSize(9);
                            });

                            headerRow.RelativeItem(1).AlignRight().AlignMiddle().Column(col =>
                            {
                                var logo2Path = ResolveFilePath(template?.Logo2Url);
                                if (logo2Path != null)
                                {
                                    try { col.Item().Height(65).Image(logo2Path).FitHeight(); }
                                    catch { }
                                }
                            });
                        });

                        // Title
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(4).AlignCenter()
                            .Text(voucherType).Bold().FontSize(13);

                        // Voucher details - two columns
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(detailRow =>
                        {
                            detailRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                            {
                                col.Item().Text("Voucher Details").Bold().FontSize(10);
                                col.Item().PaddingTop(3).Text($"Voucher No : {voucherNo}").FontSize(9);
                                col.Item().Text($"Date : {voucherDate:dd/MM/yyyy hh:mm tt}").FontSize(9);
                                col.Item().Text($"Branch : {branchName}").FontSize(9);
                                col.Item().Text($"Created : {createdDate:dd/MM/yyyy hh:mm tt}").FontSize(9);
                            });

                            detailRow.RelativeItem(1).Padding(6).Column(col =>
                            {
                                col.Item().Text("Payment Info").Bold().FontSize(10);
                                col.Item().PaddingTop(3).Text($"Payment Method : {paymentMethod}").FontSize(9);
                                col.Item().Text($"Transaction Type : {transactionType}").FontSize(9);
                                col.Item().Text($"Account : {paymentLedgerName}").FontSize(9);
                            });
                        });
                    });

                    // ── CONTENT ──
                    page.Content().BorderLeft(1).BorderRight(1).BorderColor(Colors.Black).Column(contentCol =>
                    {
                        // Entries table
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                        {
                            col.Item().Text("Particulars").Bold().FontSize(11);
                            col.Item().PaddingTop(4).Table(table =>
                            {
                                table.ColumnsDefinition(c =>
                                {
                                    c.ConstantColumn(40);   // Sl
                                    c.RelativeColumn(3);    // Ledger / Party
                                    c.RelativeColumn(3);    // Narration
                                    c.RelativeColumn(2);    // Amount
                                });

                                table.Header(header =>
                                {
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Sl").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Ledger / Party").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).Text("Narration").Bold().FontSize(9);
                                    header.Cell().BorderBottom(1).BorderColor(Colors.Black).Padding(3).AlignRight().Text("Amount").Bold().FontSize(9);
                                });

                                int sl = 1;
                                foreach (var entry in entries)
                                {
                                    table.Cell().Padding(3).Text(sl.ToString()).FontSize(9);
                                    table.Cell().Padding(3).Text(entry.LedgerName).FontSize(9);
                                    table.Cell().Padding(3).Text(entry.Narration ?? "").FontSize(9);
                                    table.Cell().Padding(3).AlignRight().Text($"₹{entry.Amount:N2}").FontSize(9);
                                    sl++;
                                }
                            });
                        });

                        // Summary
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Column(col =>
                        {
                            col.Item().AlignRight().Text($"Total Amount : ₹{totalAmount:N2}").Bold().FontSize(12);
                            col.Item().PaddingTop(4).AlignRight().Text($"Outstanding Balance : ₹{outstandingBalance:N2}").FontSize(10);
                            col.Item().PaddingTop(6).Text(ConvertToWords(totalAmount)).Italic().FontSize(9);
                        });

                        // Remarks
                        if (!string.IsNullOrEmpty(remarks))
                        {
                            contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                            {
                                col.Item().Text("Remarks").Bold().FontSize(9);
                                col.Item().Text(remarks).FontSize(9);
                            });
                        }

                        // Signature area
                        contentCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).PaddingTop(40).Row(sigRow =>
                        {
                            sigRow.RelativeItem(1).AlignCenter().Column(col =>
                            {
                                col.Item().BorderTop(1).BorderColor(Colors.Grey.Medium).PaddingTop(3).AlignCenter().Text("Received By").FontSize(9);
                            });
                            sigRow.RelativeItem(1).AlignCenter().Column(col =>
                            {
                                col.Item().BorderTop(1).BorderColor(Colors.Grey.Medium).PaddingTop(3).AlignCenter().Text("Authorized Signatory").FontSize(9);
                            });
                        });
                    });

                    // ── FOOTER ──
                    page.Footer().BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black)
                        .Padding(8).AlignCenter()
                        .Text("This is a computer-generated voucher.").FontSize(10).Italic();
                });
            });

            return document.GeneratePdf();
        }

        private static string? ResolveFilePath(string? relativeUrl)
        {
            if (string.IsNullOrEmpty(relativeUrl)) return null;

            var wwwrootPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var fullPath = Path.Combine(wwwrootPath, relativeUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

            return File.Exists(fullPath) ? fullPath : null;
        }

        private static string ConvertToWords(decimal amount)
        {
            var rupees = (long)Math.Floor(amount);
            var paise = (int)((amount - rupees) * 100);

            var result = ConvertNumberToWords(rupees) + " Rupees";
            if (paise > 0)
                result += " and " + ConvertNumberToWords(paise) + " Paise";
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

            if (number >= 10000000) { words += ConvertNumberToWords(number / 10000000) + " Crore "; number %= 10000000; }
            if (number >= 100000) { words += ConvertNumberToWords(number / 100000) + " Lakh "; number %= 100000; }
            if (number >= 1000) { words += ConvertNumberToWords(number / 1000) + " Thousand "; number %= 1000; }
            if (number >= 100) { words += ConvertNumberToWords(number / 100) + " Hundred "; number %= 100; }

            if (number > 0)
            {
                if (number < 20)
                    words += ones[number];
                else
                {
                    words += tens[number / 10];
                    if (number % 10 > 0) words += " " + ones[number % 10];
                }
            }

            return words.Trim();
        }

        // ═══════════════════════════════════════
        //  WTS preference helpers
        // ═══════════════════════════════════════

        private static HashSet<string> GetVisibleColumns(A4Template? template)
        {
            if (string.IsNullOrEmpty(template?.VisibleColumns))
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var list = JsonSerializer.Deserialize<List<string>>(template.VisibleColumns);
                return new HashSet<string>(list ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            }
            catch { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
        }

        private static bool IsHeaderFieldVisible(A4Template? template, string fieldName, bool defaultValue = true)
        {
            if (string.IsNullOrEmpty(template?.HeaderSettings)) return defaultValue;

            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, bool>>(template.HeaderSettings);
                if (dict != null && dict.TryGetValue(fieldName, out var val)) return val;
            }
            catch { /* ignore */ }

            return defaultValue;
        }

        private static bool IsFooterFieldVisible(A4Template? template, string fieldName, bool defaultValue = true)
        {
            if (string.IsNullOrEmpty(template?.FooterSettings)) return defaultValue;

            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, bool>>(template.FooterSettings);
                if (dict != null && dict.TryGetValue(fieldName, out var val)) return val;
            }
            catch { /* ignore */ }

            return defaultValue;
        }

        // ═══════════════════════════════════════
        //  Dynamic column definitions
        // ═══════════════════════════════════════

        private record ColDef(string[] Keys, string Header, float Width, bool IsRelative, string Align);

        // ═══════════════════════════════════════
        //  Invoice language (from GeneralSettings)
        // ═══════════════════════════════════════
        private enum InvoiceLanguageMode { English, Arabic, Both }

        private static InvoiceLanguageMode ParseInvoiceLanguage(string? language) =>
            (language ?? "").Trim().ToLowerInvariant() switch
            {
                "arabic" => InvoiceLanguageMode.Arabic,
                "english and arabic" => InvoiceLanguageMode.Both,
                _ => InvoiceLanguageMode.English
            };

        private static readonly Dictionary<string, string> ArabicLabels = new()
        {
            ["TAX INVOICE"] = "فاتورة ضريبية",
            ["Sales"] = "المبيعات",
            ["GSTIN"] = "الرقم الضريبي",
            ["Party"] = "العميل",
            ["Party Address"] = "عنوان العميل",
            ["Party Phone"] = "هاتف العميل",
            ["Transport & Shipping Details"] = "تفاصيل النقل والشحن",
            ["Transport Mode"] = "وسيلة النقل",
            ["Vehicle No"] = "رقم المركبة",
            ["Delivery Location"] = "موقع التسليم",
            ["Delivery Date"] = "تاريخ التسليم",
            ["Invoice No"] = "رقم الفاتورة",
            ["Invoice Date"] = "تاريخ الفاتورة",
            ["Invoice Time"] = "وقت الفاتورة",
            ["Inv Mode"] = "طريقة الدفع",
            ["Tax Mode"] = "نوع الضريبة",
            ["Walk-in Customer"] = "عميل نقدي",
            ["No"] = "رقم",
            ["Description"] = "الوصف",
            ["Hsncode"] = "رمز HSN",
            ["Qty"] = "الكمية",
            ["Price"] = "السعر",
            ["Taxable"] = "الخاضع",
            ["Amt"] = "المبلغ",
            ["Total"] = "الإجمالي",
            ["CGST"] = "ض.مركزية",
            ["SGST"] = "ض.ولائية",
            ["IGST"] = "ض.متكاملة",
            ["VAT"] = "ض.م",
            ["Previous Balance"] = "الرصيد السابق",
            ["Current Balance"] = "الرصيد الحالي",
            ["Total Taxable"] = "إجمالي الخاضع",
            ["Total Tax"] = "إجمالي الضريبة",
            ["TnC"] = "الشروط والأحكام",
            ["Old Balance Amount"] = "الرصيد السابق",
            ["Service Charge"] = "رسوم الخدمة",
            ["Current Bill Amount"] = "الفاتورة الحالية",
            ["Total Amount"] = "الإجمالي",
            ["Paid Amount"] = "المدفوع",
            ["Balance Amount"] = "المتبقي",
            ["Bank Account Details"] = "تفاصيل الحساب البنكي",
            ["ACC  NAME"] = "اسم الحساب",
            ["ACCOUNT NO"] = "رقم الحساب",
            ["BANK"] = "البنك",
            ["BRANCH"] = "الفرع",
            ["IFSC"] = "رمز IFSC",
            ["UPI ID"] = "معرف UPI",
            ["FOR"] = "عن",
            ["Authorised Signature"] = "التوقيع المعتمد",
        };

        // Rounds to the nearest 0.5 (e.g. 10.25 -> 10, 10.55 -> 10.5, 10.85 -> 11, 52499.96 -> 52500).
        private static decimal RoundToHalf(decimal value)
            => Math.Round(value * 2m, MidpointRounding.ToEven) / 2m;

        // Returns the label in the configured invoice language.
        // Both mode keeps English and Arabic on one line to avoid doubling the layout height.
        private static string T(string english, InvoiceLanguageMode lang)
        {
            if (lang == InvoiceLanguageMode.English) return english;
            if (!ArabicLabels.TryGetValue(english, out var arabic)) return english;
            return lang == InvoiceLanguageMode.Arabic ? arabic : $"{english} / {arabic}";
        }

        // Wraps a Latin/numeric value in LTR isolate marks so bidi reordering doesn't scramble it
        // when placed next to Arabic text. No-op for English-only invoices.
        private static string Iso(string? value, InvoiceLanguageMode lang)
            => lang == InvoiceLanguageMode.English ? (value ?? string.Empty) : $"\u2066{value}\u2069";

        private static List<ColDef> BuildColumnDefs(bool isSingleTax, string singleTaxHeader = "IGST", InvoiceLanguageMode lang = InvoiceLanguageMode.English)
        {
            if (isSingleTax)
            {
                return new List<ColDef>
                {
                    new(new[]{"No"}, T("No", lang), 25, false, "center"),
                    new(new[]{"ProductName"}, T("Description", lang), 3, true, "left"),
                    new(new[]{"hsncode"}, T("Hsncode", lang), 55, false, "center"),
                    new(new[]{"Qty"}, T("Qty", lang), 30, false, "center"),
                    new(new[]{"RateIN","Price"}, T("Price", lang), 55, false, "right"),
                    new(new[]{"GrossAmt","Taxable"}, T("Taxable", lang), 60, false, "right"),
                    new(new[]{"GST"}, T(singleTaxHeader, lang), 35, false, "center"),
                    new(new[]{"GstAmt"}, T("Amt", lang), 55, false, "right"),
                    new(new[]{"Total"}, T("Total", lang), 65, false, "right"),
                };
            }

            return new List<ColDef>
            {
                new(new[]{"No"}, T("No", lang), 25, false, "center"),
                new(new[]{"ProductName"}, T("Description", lang), 3, true, "left"),
                new(new[]{"hsncode"}, T("Hsncode", lang), 55, false, "center"),
                new(new[]{"Qty"}, T("Qty", lang), 30, false, "center"),
                new(new[]{"RateIN","Price"}, T("Price", lang), 50, false, "right"),
                new(new[]{"GrossAmt","Taxable"}, T("Taxable", lang), 55, false, "right"),
                new(new[]{"cgst"}, T("CGST", lang), 30, false, "center"),
                new(new[]{"cgstAmt"}, T("Amt", lang), 45, false, "right"),
                new(new[]{"sgst"}, T("SGST", lang), 30, false, "center"),
                new(new[]{"sgstAmt"}, T("Amt", lang), 45, false, "right"),
                new(new[]{"Total"}, T("Total", lang), 60, false, "right"),
            };
        }

        private static string GetCellValue(A4InvoiceItem item, string key)
        {
            return key switch
            {
                "No" => item.SNo.ToString(),
                "ProductName" => item.Description,
                "hsncode" => item.HSNCode,
                "Qty" => item.Quantity.ToString("G29"),
                "RateIN" or "Price" => item.Rate.ToString("N2"),
                "GrossAmt" or "Taxable" => item.Taxable.ToString("N2"),
                "cgst" or "sgst" => (item.TaxPercent / 2).ToString("G29"),
                "cgstAmt" or "sgstAmt" => Math.Round(item.Tax / 2, 2).ToString("N3"),
                "GST" => item.TaxPercent.ToString("G29"),
                "GstAmt" => item.Tax.ToString("N3"),
                "Total" => item.Amount.ToString("N2"),
                _ => ""
            };
        }

        // ═══════════════════════════════════════
        //  Internal data models
        // ═══════════════════════════════════════

        private class A4InvoiceData
        {
            public Store Store { get; set; } = default!;
            public Branch? Branch { get; set; }
            public Customer? Customer { get; set; }
            public SalesHeader Sale { get; set; } = default!;
            public A4Template? Template { get; set; }
            public List<A4InvoiceItem> Items { get; set; } = new();
            public string TotalInWords { get; set; } = "";
            public decimal PreviousBalance { get; set; }
            public decimal CurrentBalance { get; set; }
            public bool BillAmountRoundOff { get; set; }
            public InvoiceLanguageMode Lang { get; set; } = InvoiceLanguageMode.English;
        }

        private class A4InvoiceItem
        {
            public int SNo { get; set; }
            public string Description { get; set; } = "";
            public string HSNCode { get; set; } = "";
            public decimal Quantity { get; set; }
            public decimal Rate { get; set; }
            public decimal Taxable { get; set; }
            public decimal TaxPercent { get; set; }
            public decimal Tax { get; set; }
            public decimal Amount { get; set; }
            public string? GstType { get; set; }
        }

        // ═══════════════════════════════════════
        //  QUOTATION PDF GENERATION
        // ═══════════════════════════════════════

        public async Task<byte[]?> GenerateA4QuotationPdfAsync(string quotationNo)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue) return null;

            var quotation = await _db.QuotationHeaders
                .FilterByTenant(_tenantService)
                .Include(q => q.QuotationItems!)
                    .ThenInclude(i => i.Item)
                .Include(q => q.QuotationItems!)
                    .ThenInclude(i => i.Variant)
                .FirstOrDefaultAsync(q => q.QuotationNo == quotationNo);

            if (quotation == null) return null;

            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null) return null;

            Branch? branch = null;
            if (quotation.BranchId.HasValue)
                branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == quotation.BranchId.Value);

            Customer? customer = null;
            if (quotation.CustomerId.HasValue)
                customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == quotation.CustomerId.Value);

            A4Template? template = null;
            if (quotation.BranchId.HasValue)
            {
                template = await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == quotation.BranchId && t.IsDefault);
                template ??= await _db.A4Templates
                    .FirstOrDefaultAsync(t => t.StoreId == storeId && t.BranchId == quotation.BranchId);
            }

            // QuotationItem.Tax stores the tax PERCENTAGE (not a tax amount).
            // Whether a line is tax-inclusive or tax-exclusive is inferred from the
            // stored amount, mirroring the frontend logic:
            //   Inclusive  → amount = rate * qty
            //   Exclusive  → amount = rate * (1 + tax/100) * qty
            var items = quotation.QuotationItems?.Select((qi, idx) =>
            {
                var taxPercent = qi.Tax;
                var baseAmount = qi.Rate * qi.Quantity;
                var exclusiveAmount = baseAmount * (1 + taxPercent / 100m);

                bool isInclusive = taxPercent > 0
                    && Math.Abs(qi.Amount - baseAmount) <= Math.Abs(qi.Amount - exclusiveAmount);

                decimal taxable;
                decimal taxAmount;
                if (isInclusive)
                {
                    taxAmount = taxPercent > 0 ? qi.Amount * taxPercent / (100m + taxPercent) : 0;
                    taxable = qi.Amount - taxAmount;
                }
                else
                {
                    taxable = baseAmount;
                    taxAmount = baseAmount * taxPercent / 100m;
                }

                return new A4InvoiceItem
                {
                    SNo = idx + 1,
                    Description = qi.Item?.ItemName ?? "",
                    HSNCode = qi.Item?.HSNCode ?? "",
                    Quantity = qi.Quantity,
                    Rate = qi.Rate,
                    TaxPercent = taxPercent,
                    Tax = Math.Round(taxAmount, 2),
                    Taxable = Math.Round(taxable, 2),
                    Amount = qi.Amount
                };
            }).ToList() ?? new List<A4InvoiceItem>();

            var data = new A4QuotationData
            {
                Store = store,
                Branch = branch,
                Customer = customer,
                Quotation = quotation,
                Template = template,
                Items = items,
                TotalInWords = ConvertToWords(quotation.GrandTotal)
            };

            var document = BuildQuotationDocument(data);
            return document.GeneratePdf();
        }

        private Document BuildQuotationDocument(A4QuotationData data)
        {
            var store = data.Store;
            var branch = data.Branch;
            var customer = data.Customer;
            var quotation = data.Quotation;
            var template = data.Template;
            var items = data.Items;

            // Quotation-specific column definitions with proper labels
            var colDefs = BuildQuotationColumnDefs();

            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(12, Unit.Millimetre);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

                    // ── HEADER: Store + Title + Party/Quotation details + Optical ──
                    page.Header().Border(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // ═══════════════════════════════════════
                        //  STORE INFO: Logo1 | Store Name/Address | Logo2
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Padding(8).Row(headerRow =>
                        {
                            // Logo 1 (left)
                            headerRow.RelativeItem(1).AlignLeft().AlignMiddle().Column(col =>
                            {
                                var logo1Path = ResolveFilePath(template?.Logo1Url);
                                if (logo1Path != null)
                                {
                                    try { col.Item().Height(60).Image(logo1Path).FitHeight(); }
                                    catch { }
                                }
                            });

                            // Store info (center)
                            headerRow.RelativeItem(3).AlignCenter().PaddingVertical(2).Column(col =>
                            {
                                col.Item().AlignCenter().Text(store.StoreName).Bold().FontSize(16);

                                var addressParts = new List<string>();
                                if (!string.IsNullOrEmpty(branch?.Address ?? store.Address))
                                    addressParts.Add(branch?.Address ?? store.Address!);
                                if (!string.IsNullOrEmpty(branch?.City ?? store.City))
                                    addressParts.Add(branch?.City ?? store.City!);
                                if (!string.IsNullOrEmpty(branch?.Pincode))
                                    addressParts.Add(branch.Pincode);

                                if (addressParts.Count > 0)
                                    col.Item().AlignCenter().Text(string.Join(", ", addressParts)).FontSize(9);

                                if (!string.IsNullOrEmpty(store.Phone))
                                    col.Item().AlignCenter().Text($"Phone : {store.Phone}").FontSize(9);

                                if (!string.IsNullOrEmpty(store.GSTIN))
                                    col.Item().AlignCenter().Text($"GSTIN : {store.GSTIN}").FontSize(9);
                            });

                            // Logo 2 (right)
                            headerRow.RelativeItem(1).AlignRight().AlignMiddle().Column(col =>
                            {
                                var logo2Path = ResolveFilePath(template?.Logo2Url);
                                if (logo2Path != null)
                                {
                                    try { col.Item().Height(60).Image(logo2Path).FitHeight(); }
                                    catch { }
                                }
                            });
                        });

                        // ═══════════════════════════════════════
                        //  QUOTATION title (centered, bold)
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(5).AlignCenter()
                            .Text("QUOTATION").Bold().FontSize(14);

                        // ═══════════════════════════════════════
                        //  PARTY DETAILS (left) + QUOTATION INFO (right)
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(detailRow =>
                        {
                            // Left: Party details
                            detailRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black).Column(col =>
                            {
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3).Text(text =>
                                {
                                    text.Span("Party").FontSize(9);
                                    text.Span($"          : {customer?.Name ?? "Walk-in Customer"}").Bold().FontSize(9);
                                });
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3).Text(text =>
                                {
                                    text.Span("GSTIN").FontSize(9);
                                    text.Span($"         : {customer?.GSTIN ?? "-"}").FontSize(9);
                                });
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black).PaddingHorizontal(6).PaddingVertical(3)
                                    .Text($"Address       : {customer?.Address ?? customer?.Location ?? ""}").FontSize(9);
                                col.Item().PaddingHorizontal(6).PaddingVertical(3).Text($"Phone         : {customer?.MobileNumber ?? ""}").FontSize(9);
                            });

                            // Right: Quotation details
                            detailRow.RelativeItem(1).Column(col =>
                            {
                                InvoiceDetailRowBordered(col, "Quotation No", $": {quotation.QuotationNo}");
                                InvoiceDetailRowBordered(col, "Quotation Date", $": {quotation.QuotationDate:dd-MMM-yyyy}");
                                col.Item().PaddingHorizontal(6).PaddingVertical(3).Row(r =>
                                {
                                    r.RelativeItem().Text("Quotation Time").FontSize(9);
                                    r.RelativeItem().Text($": {quotation.QuotationDate:hh:mm tt}").FontSize(9);
                                });
                            });
                        });

                        // ═══════════════════════════════════════
                        //  TRANSPORT DETAILS (optional)
                        // ═══════════════════════════════════════
                        var showTransport = template?.ShowTransportDetails ?? true;
                        var hasTransport = !string.IsNullOrWhiteSpace(quotation.TransportMode)
                            || !string.IsNullOrWhiteSpace(quotation.VehicleNumber)
                            || !string.IsNullOrWhiteSpace(quotation.DeliveryLocation)
                            || quotation.DeliveryDate.HasValue;

                        if (showTransport && hasTransport)
                        {
                            mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Column(col =>
                            {
                                col.Item().BorderBottom(0.5f).BorderColor(Colors.Black)
                                    .PaddingHorizontal(6).PaddingVertical(3)
                                    .Text("Transport & Shipping Details").Bold().FontSize(9);

                                col.Item().Row(tr =>
                                {
                                    tr.RelativeItem(1).BorderRight(0.5f).BorderColor(Colors.Black).Column(c =>
                                    {
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"Transport Mode - {quotation.TransportMode ?? "-"}").FontSize(9);
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"Vehicle No - {quotation.VehicleNumber ?? "-"}").FontSize(9);
                                    });
                                    tr.RelativeItem(1).Column(c =>
                                    {
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"Delivery Location - {quotation.DeliveryLocation ?? "-"}").FontSize(9);
                                        c.Item().PaddingHorizontal(6).PaddingVertical(2)
                                            .Text($"Delivery Date - {quotation.DeliveryDate?.ToString("dd-MMM-yyyy") ?? "-"}").FontSize(9);
                                    });
                                });
                            });
                        }

                    });

                    // ── CONTENT: Items table (starts after header) ──
                    page.Content().BorderLeft(1).BorderRight(1).BorderColor(Colors.Black).Column(contentCol =>
                    {
                        contentCol.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var col in colDefs)
                                {
                                    if (col.IsRelative)
                                        columns.RelativeColumn(col.Width);
                                    else
                                        columns.ConstantColumn(col.Width);
                                }
                            });

                            // Table header row (bold, bordered)
                            table.Header(h =>
                            {
                                foreach (var col in colDefs)
                                {
                                    h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                        .Padding(3)
                                        .AlignCenter()
                                        .Text(col.Header).Bold().FontSize(8);
                                }
                            });

                            // Item rows
                            foreach (var item in items)
                            {
                                foreach (var col in colDefs)
                                {
                                    var value = GetCellValue(item, col.Keys[0]);
                                    if (col.Align == "center")
                                        BCC(table, value);
                                    else if (col.Align == "left")
                                        BC(table, value, false);
                                    else
                                        BC(table, value);
                                }
                            }
                        });

                        // Fill remaining content area with column grid lines
                        contentCol.Item().Extend().Row(gridRow =>
                        {
                            for (int i = 0; i < colDefs.Count; i++)
                            {
                                var col = colDefs[i];
                                var isLast = i == colDefs.Count - 1;

                                if (col.IsRelative)
                                {
                                    var item = gridRow.RelativeItem(col.Width);
                                    if (!isLast) item.BorderRight(0.5f).BorderColor(Colors.Black);
                                }
                                else
                                {
                                    var item = gridRow.ConstantItem(col.Width);
                                    if (!isLast) item.BorderRight(0.5f).BorderColor(Colors.Black);
                                }
                            }
                        });
                    });

                    // ── FOOTER: Totals, Payment Summary, TnC, Bank, Signature ──
                    page.Footer().BorderLeft(1).BorderRight(1).BorderBottom(1).BorderColor(Colors.Black).Column(mainCol =>
                    {
                        // ═══════════════════════════════════════
                        //  ITEM COUNT + TOTAL ROW
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderTop(1).BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingVertical(4).Row(r =>
                        {
                            foreach (var col in colDefs)
                            {
                                var primaryKey = col.Keys[0];
                                if (primaryKey == "Qty")
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width).AlignCenter().Text(items.Count.ToString()).FontSize(9);
                                    else
                                        r.ConstantItem(col.Width).AlignCenter().Text(items.Count.ToString()).FontSize(9);
                                }
                                else if (primaryKey == "Total")
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width).AlignRight().PaddingRight(3).Text(quotation.GrandTotal.ToString("N2")).Bold().FontSize(10);
                                    else
                                        r.ConstantItem(col.Width).AlignRight().PaddingRight(3).Text(quotation.GrandTotal.ToString("N2")).Bold().FontSize(10);
                                }
                                else
                                {
                                    if (col.IsRelative)
                                        r.RelativeItem(col.Width);
                                    else
                                        r.ConstantItem(col.Width);
                                }
                            }
                        });

                        // ═══════════════════════════════════════
                        //  AMOUNT IN WORDS
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                            .PaddingHorizontal(8).PaddingVertical(4)
                            .Text($"{data.TotalInWords}").Bold().FontSize(9);

                        // ═══════════════════════════════════════
                        //  TAX SUMMARY + PAYMENT CALCULATION
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(summaryRow =>
                        {
                            // Left: Tax breakdown
                            summaryRow.RelativeItem(1).BorderRight(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(5).Column(col =>
                            {
                                var totalTaxable = items.Sum(i => i.Taxable);
                                var totalTax = quotation.TaxAmount;

                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().Text("Total Taxable").FontSize(9);
                                    r.ConstantItem(10).Text(":").FontSize(9);
                                    r.ConstantItem(80).AlignRight().Text($"\u20b9{totalTaxable:N2}").FontSize(9);
                                });
                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().Text("Total Tax").FontSize(9);
                                    r.ConstantItem(10).Text(":").FontSize(9);
                                    r.ConstantItem(80).AlignRight().Text($"\u20b9{totalTax:N2}").FontSize(9);
                                });
                            });

                            // Right: Payment calculation (Grand Total, Advance, Remaining)
                            summaryRow.RelativeItem(1).PaddingHorizontal(8).PaddingVertical(5).Column(col =>
                            {
                                var advanceAmount = quotation.AdvancePaymentAmount ?? 0;
                                var remainingAmount = quotation.GrandTotal - advanceAmount;

                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().Text("Grand Total").Bold().FontSize(9);
                                    r.ConstantItem(10).Text(":").Bold().FontSize(9);
                                    r.ConstantItem(80).AlignRight().Text($"\u20b9{quotation.GrandTotal:N2}").Bold().FontSize(9);
                                });
                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().Text("Advance Amount").FontSize(9);
                                    r.ConstantItem(10).Text(":").FontSize(9);
                                    r.ConstantItem(80).AlignRight().Text($"\u20b9{advanceAmount:N2}").FontSize(9);
                                });
                                col.Item().Row(r =>
                                {
                                    r.RelativeItem().Text("Remaining Amount").Bold().FontSize(9);
                                    r.ConstantItem(10).Text(":").Bold().FontSize(9);
                                    r.ConstantItem(80).AlignRight().Text($"\u20b9{remainingAmount:N2}").Bold().FontSize(9);
                                });
                            });
                        });

                        // ═══════════════════════════════════════
                        //  EYE PRESCRIPTION (only when opticalMode is true)
                        // ═══════════════════════════════════════
                        if (quotation.OpticalMode)
                        {
                            mainCol.Item().BorderBottom(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(10).PaddingVertical(8).Column(optCol =>
                            {
                                // Title with spacing
                                optCol.Item().PaddingBottom(6).AlignCenter()
                                    .Text("EYE PRESCRIPTION").Bold().FontSize(11);

                                // Prescription table
                                optCol.Item().AlignCenter().Table(optTable =>
                                {
                                    optTable.ColumnsDefinition(cols =>
                                    {
                                        cols.ConstantColumn(55);  // Eye
                                        cols.ConstantColumn(60);  // SPH
                                        cols.ConstantColumn(60);  // CYL
                                        cols.ConstantColumn(50);  // AXIS
                                        cols.ConstantColumn(50);  // ADD
                                        cols.ConstantColumn(60);  // PRISM
                                        cols.ConstantColumn(50);  // PD
                                    });

                                    // Header row
                                    optTable.Header(h =>
                                    {
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("Eye").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("SPH").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("CYL").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("AXIS").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("ADD").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("PRISM").Bold().FontSize(8);
                                        h.Cell().Border(0.5f).BorderColor(Colors.Black).Background(Colors.Grey.Lighten3)
                                            .Padding(4).AlignCenter().Text("PD").Bold().FontSize(8);
                                    });

                                    // Right Eye row
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text("Right").Bold().FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightSph?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightCyl?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightAxis?.ToString() ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightAdd?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightPrism ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeRightPd?.ToString("N1") ?? "-").FontSize(8);

                                    // Left Eye row
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text("Left").Bold().FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftSph?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftCyl?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftAxis?.ToString() ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftAdd?.ToString("N2") ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftPrism ?? "-").FontSize(8);
                                    optTable.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(quotation.EyeLeftPd?.ToString("N1") ?? "-").FontSize(8);
                                });

                                // Reading Addition & Total PD
                                optCol.Item().PaddingTop(6).PaddingHorizontal(20).Row(r =>
                                {
                                    r.RelativeItem().Text(text =>
                                    {
                                        text.Span("Reading Addition : ").Bold().FontSize(9);
                                        text.Span(quotation.ReadingAddition?.ToString("N2") ?? "-").FontSize(9);
                                    });
                                    r.RelativeItem().AlignRight().Text(text =>
                                    {
                                        text.Span("Total PD : ").Bold().FontSize(9);
                                        text.Span(quotation.TotalPd?.ToString("N1") ?? "-").FontSize(9);
                                    });
                                });
                            });
                        }

                        // ═══════════════════════════════════════
                        //  TnC (left) + GRAND TOTAL (right)
                        // ═══════════════════════════════════════
                        mainCol.Item().BorderBottom(1).BorderColor(Colors.Black).Row(tncBillRow =>
                        {
                            // Left: Terms & Conditions
                            tncBillRow.RelativeItem(3).BorderRight(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(5).Column(col =>
                            {
                                if (!string.IsNullOrEmpty(template?.TermsAndConditions))
                                {
                                    col.Item().Text(text =>
                                    {
                                        text.Span("Terms & Conditions: ").Bold().FontSize(7);
                                        text.Span(template.TermsAndConditions).FontSize(7);
                                    });
                                }
                            });

                            // Right: Grand Total (bold, prominent)
                            tncBillRow.RelativeItem(2).PaddingHorizontal(10).PaddingVertical(6)
                                .AlignRight().AlignMiddle().Column(col =>
                            {
                                col.Item().AlignRight()
                                    .Text($"Grand Total : \u20b9{quotation.GrandTotal:N2}").Bold().FontSize(13);
                            });
                        });

                        // ═══════════════════════════════════════
                        //  BANK DETAILS + QR CODE + SIGNATURE
                        // ═══════════════════════════════════════
                        mainCol.Item().Row(footerRow =>
                        {
                            // Left: Bank Account Details
                            footerRow.RelativeItem(4).BorderRight(1).BorderColor(Colors.Black)
                                .PaddingHorizontal(8).PaddingVertical(6).Column(col =>
                            {
                                if (!string.IsNullOrEmpty(template?.BankAccountName))
                                {
                                    col.Item().Text(":::::::::: Bank Account Details ::::::::::").Bold().FontSize(8);
                                    col.Item().PaddingTop(4);
                                    col.Item().Text($"ACC NAME   : {template.BankAccountName}").FontSize(8);
                                    col.Item().Text($"ACCOUNT NO : {template.AccountNo}").FontSize(8);
                                    col.Item().Text($"BANK       : {template.Bank}").FontSize(8);
                                    col.Item().Text($"BRANCH     : {template.BankBranch}").FontSize(8);
                                    col.Item().Text($"IFSC       : {template.IFSC}").FontSize(8);
                                    if (!string.IsNullOrEmpty(template.UpiId))
                                        col.Item().Text($"UPI ID     : {template.UpiId}").FontSize(8);
                                }
                            });

                            // Center: QR Code
                            footerRow.RelativeItem(2).BorderRight(1).BorderColor(Colors.Black)
                                .AlignCenter().AlignMiddle().Padding(6).Column(col =>
                            {
                                var qrPath = ResolveFilePath(template?.QRCodeImageUrl);
                                if (qrPath != null)
                                {
                                    try { col.Item().AlignCenter().Height(80).Image(qrPath).FitHeight(); }
                                    catch { }
                                }
                            });

                            // Right: FOR STORE + Seal + Signature
                            footerRow.RelativeItem(4).PaddingHorizontal(8).PaddingVertical(6).Column(col =>
                            {
                                col.Item().AlignCenter().Text($"FOR {store.StoreName.ToUpper()}").Bold().FontSize(9);

                                var sealPath = ResolveFilePath(template?.SealImageUrl);
                                if (sealPath != null)
                                {
                                    try { col.Item().PaddingTop(5).AlignCenter().Height(55).Image(sealPath).FitHeight(); }
                                    catch { }
                                }
                                else
                                {
                                    col.Item().PaddingTop(30);
                                }

                                col.Item().PaddingTop(5).AlignCenter().Text("Authorised Signature").FontSize(8);
                            });
                        });
                    });
                });
            });
        }

        /// <summary>
        /// Quotation-specific column definitions with proper labels (HSN Code, CGST%, SGST% etc.)
        /// </summary>
        private static List<ColDef> BuildQuotationColumnDefs()
        {
            return new List<ColDef>
            {
                new(new[]{"No"}, "No", 25, false, "center"),
                new(new[]{"ProductName"}, "Description", 4, true, "left"),
                new(new[]{"hsncode"}, "HSN Code", 55, false, "center"),
                new(new[]{"Qty"}, "Qty", 32, false, "center"),
                new(new[]{"RateIN","Price"}, "Price", 52, false, "right"),
                new(new[]{"GrossAmt","Taxable"}, "Taxable", 58, false, "right"),
                new(new[]{"cgst"}, "CGST%", 35, false, "center"),
                new(new[]{"cgstAmt"}, "Amt", 48, false, "right"),
                new(new[]{"sgst"}, "SGST%", 35, false, "center"),
                new(new[]{"sgstAmt"}, "Amt", 48, false, "right"),
                new(new[]{"Total"}, "Total", 62, false, "right"),
            };
        }

        private class A4QuotationData
        {
            public Store Store { get; set; } = default!;
            public Branch? Branch { get; set; }
            public Customer? Customer { get; set; }
            public QuotationHeader Quotation { get; set; } = default!;
            public A4Template? Template { get; set; }
            public List<A4InvoiceItem> Items { get; set; } = new();
            public string TotalInWords { get; set; } = "";
        }
    }
}
