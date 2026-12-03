using System.Drawing.Printing;
using System.Runtime.InteropServices;
using LocalPrintService;

var builder = WebApplication.CreateBuilder(args);

// Run as Windows Service when installed
builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "BillexLocalPrintService";
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddSingleton<RawPrinterHelper>();

var app = builder.Build();

app.UseCors();

// ── Health check ───────────────────────────────────────────────
app.MapGet("/health", () => Results.Ok(new { status = "running", service = "BillexLocalPrintService" }));

// ── List installed printers ────────────────────────────────────
app.MapGet("/printers", () =>
{
    var printers = new List<object>();
    foreach (string name in PrinterSettings.InstalledPrinters)
    {
        printers.Add(new { name, isDefault = name == new PrinterSettings().PrinterName });
    }
    return Results.Ok(printers);
});

// ── Print HTML content ─────────────────────────────────────────
app.MapPost("/print", async (HttpContext ctx, RawPrinterHelper helper) =>
{
    PrintRequest? request;
    try
    {
        request = await ctx.Request.ReadFromJsonAsync<PrintRequest>();
    }
    catch
    {
        return Results.BadRequest(new { error = "Invalid JSON body" });
    }

    if (request == null || string.IsNullOrWhiteSpace(request.Content))
        return Results.BadRequest(new { error = "Content is required" });

    var printerName = request.PrinterName;

    // If no printer specified, use default
    if (string.IsNullOrWhiteSpace(printerName))
    {
        printerName = new PrinterSettings().PrinterName;
    }

    // Validate printer exists
    bool printerExists = false;
    foreach (string name in PrinterSettings.InstalledPrinters)
    {
        if (string.Equals(name, printerName, StringComparison.OrdinalIgnoreCase))
        {
            printerExists = true;
            printerName = name; // use exact casing
            break;
        }
    }

    if (!printerExists)
        return Results.NotFound(new { error = $"Printer '{printerName}' not found on this system" });

    try
    {
        if (request.PrintMode == "raw")
        {
            // Raw ESC/POS data (base64 encoded)
            var rawData = Convert.FromBase64String(request.Content);
            helper.SendBytesToPrinter(printerName, rawData);
        }
        else
        {
            // Text/HTML content — use GDI printing (works with all printers)
            var textContent = HtmlHelper.HtmlToPlainText(request.Content);
            GdiPrintHelper.PrintText(printerName, textContent);
        }

        return Results.Ok(new { success = true, printer = printerName });
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, title: "Print failed", statusCode: 500);
    }
});

// ── Print raw ESC/POS bytes ────────────────────────────────────
app.MapPost("/print/raw", async (HttpContext ctx, RawPrinterHelper helper) =>
{
    RawPrintRequest? request;
    try
    {
        request = await ctx.Request.ReadFromJsonAsync<RawPrintRequest>();
    }
    catch
    {
        return Results.BadRequest(new { error = "Invalid JSON body" });
    }

    if (request == null || string.IsNullOrWhiteSpace(request.Data))
        return Results.BadRequest(new { error = "Data (base64) is required" });

    var printerName = request.PrinterName;
    if (string.IsNullOrWhiteSpace(printerName))
        printerName = new PrinterSettings().PrinterName;

    bool printerExists = false;
    foreach (string name in PrinterSettings.InstalledPrinters)
    {
        if (string.Equals(name, printerName, StringComparison.OrdinalIgnoreCase))
        {
            printerExists = true;
            printerName = name;
            break;
        }
    }

    if (!printerExists)
        return Results.NotFound(new { error = $"Printer '{printerName}' not found" });

    try
    {
        var rawBytes = Convert.FromBase64String(request.Data);
        helper.SendBytesToPrinter(printerName, rawBytes);
        return Results.Ok(new { success = true, printer = printerName });
    }
    catch (FormatException)
    {
        return Results.BadRequest(new { error = "Invalid base64 data" });
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, title: "Print failed", statusCode: 500);
    }
});

app.Run();

// ── Request models ─────────────────────────────────────────────

record PrintRequest(string Content, string? PrinterName = null, string PrintMode = "text");
record RawPrintRequest(string Data, string? PrinterName = null);

// ── GDI Print Helper — works with all printers (laser, inkjet, thermal) ──

static class GdiPrintHelper
{
    public static void PrintText(string printerName, string text)
    {
        var lines = text.Split('\n');
        int lineIndex = 0;

        var doc = new PrintDocument();
        doc.PrinterSettings.PrinterName = printerName;
        doc.DefaultPageSettings.Margins = new System.Drawing.Printing.Margins(40, 40, 40, 40);

        doc.PrintPage += (sender, e) =>
        {
            var font = new System.Drawing.Font("Consolas", 10f);
            float lineHeight = font.GetHeight(e.Graphics!);
            float yPos = e.MarginBounds.Top;
            float xPos = e.MarginBounds.Left;

            while (lineIndex < lines.Length)
            {
                if (yPos + lineHeight > e.MarginBounds.Bottom)
                {
                    e.HasMorePages = true;
                    return;
                }

                var line = lines[lineIndex].TrimEnd('\r');
                e.Graphics!.DrawString(line, font, System.Drawing.Brushes.Black, xPos, yPos);
                yPos += lineHeight;
                lineIndex++;
            }

            e.HasMorePages = false;
        };

        doc.Print();
    }
}

// ── Simple HTML tag stripper ───────────────────────────────────

static partial class HtmlHelper
{
    public static string HtmlToPlainText(string html)
    {
        // Remove style/script blocks
        html = System.Text.RegularExpressions.Regex.Replace(html, @"<(style|script)[^>]*>.*?</\1>", "", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Replace <br>, </p>, </div>, </tr> with newlines
        html = System.Text.RegularExpressions.Regex.Replace(html, @"<br\s*/?>|</p>|</div>|</tr>|</li>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Replace </td> with tab
        html = System.Text.RegularExpressions.Regex.Replace(html, @"</td>", "\t", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Strip remaining tags
        html = System.Text.RegularExpressions.Regex.Replace(html, @"<[^>]+>", "");
        // Decode HTML entities
        html = System.Net.WebUtility.HtmlDecode(html);
        // Collapse multiple blank lines
        html = System.Text.RegularExpressions.Regex.Replace(html, @"\n{3,}", "\n\n");
        return html.Trim();
    }
}
