using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Available client brands for the Windows exe build.
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
    public enum WindowsExeBrand
    {
        interface360,
        mybizplus,
        interface360Global
    }

    /// <summary>
    /// Manages the distributable Windows client .exe build: upload the latest build
    /// (replacing the previous one), fetch build info, and serve a download page.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class WindowsExeController(IWebHostEnvironment env, ITenantService tenantService) : ControllerBase
    {
        private const string DownloadRequestPath = "/downloads/windowsexe";

        private class ExeMeta
        {
            public string BuildName { get; set; } = string.Empty;
            public DateTime LatestBuildDate { get; set; }
            public string Brand { get; set; } = string.Empty;
        }

        private string GetBrandFolder(WindowsExeBrand brand)
        {
            var folder = Path.Combine(env.WebRootPath, "uploads", "windowsexe", brand.ToString());
            Directory.CreateDirectory(folder);
            return folder;
        }

        private ExeMeta? ReadMeta(WindowsExeBrand brand)
        {
            var metaPath = Path.Combine(GetBrandFolder(brand), "meta.json");
            if (!System.IO.File.Exists(metaPath)) return null;

            var json = System.IO.File.ReadAllText(metaPath);
            return JsonSerializer.Deserialize<ExeMeta>(json);
        }

        /// <summary>
        /// Upload the latest Windows exe build for a brand. The previous build (and its metadata)
        /// for that brand is automatically removed so only one build per brand is ever kept.
        /// POST /api/WindowsExe/upload
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpPost("upload")]
        [RequestSizeLimit(1_073_741_824)] // 1 GB
        [RequestFormLimits(MultipartBodyLengthLimit = 1_073_741_824)]
        public async Task<IActionResult> Upload([FromForm] WindowsExeBrand brandName, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { Message = "No file uploaded." });

            if (!Path.GetExtension(file.FileName).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Only .exe files are allowed." });

            var folder = GetBrandFolder(brandName);

            // Remove the previous build for this brand so only the latest one is ever kept
            foreach (var existingFile in Directory.GetFiles(folder))
                System.IO.File.Delete(existingFile);

            var savePath = Path.Combine(folder, file.FileName);
            using (var stream = new FileStream(savePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var meta = new ExeMeta
            {
                BuildName = file.FileName,
                LatestBuildDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                Brand = brandName.ToString()
            };
            await System.IO.File.WriteAllTextAsync(Path.Combine(folder, "meta.json"), JsonSerializer.Serialize(meta));

            return Ok(new { brand = meta.Brand, buildName = meta.BuildName, latestBuildDate = meta.LatestBuildDate });
        }

        /// <summary>
        /// Get the latest uploaded build's name and upload date for a brand.
        /// GET /api/WindowsExe/latest
        /// </summary>
        [AllowAnonymous]
        [HttpGet("latest")]
        public IActionResult GetLatest([FromQuery] WindowsExeBrand brandName)
        {
            var meta = ReadMeta(brandName);
            if (meta == null)
                return NotFound(new { Message = $"No build has been uploaded yet for {brandName}." });

            return Ok(new { brand = meta.Brand, buildName = meta.BuildName, latestBuildDate = meta.LatestBuildDate });
        }

        /// <summary>
        /// Download page: shows the latest build for every brand, each with a Download button.
        /// GET /api/WindowsExe/download-page
        /// </summary>
        [AllowAnonymous]
        [HttpGet("download-page")]
        public IActionResult GetDownloadPage()
        {
            var cards = new StringBuilder();
            var count = 0;

            foreach (WindowsExeBrand brand in Enum.GetValues<WindowsExeBrand>())
            {
                var meta = ReadMeta(brand);
                if (meta == null) continue;

                count++;
                var downloadUrl = $"{DownloadRequestPath}/{brand}/{Uri.EscapeDataString(meta.BuildName)}";
                cards.Append($@"
        <div class=""card"">
            <div class=""icon"">&#128187;</div>
            <div class=""brand"">{System.Net.WebUtility.HtmlEncode(brand.ToString())}</div>
            <h1>{System.Net.WebUtility.HtmlEncode(meta.BuildName)}</h1>
            <p class=""date"">Latest build date: {meta.LatestBuildDate:dd MMM yyyy, hh:mm tt}</p>
            <a class=""btn"" href=""{downloadUrl}"" download=""{System.Net.WebUtility.HtmlEncode(meta.BuildName)}"">Download</a>
        </div>");
            }

            var bodyContent = count == 0
                ? "<div class=\"card\"><p class=\"empty\">No build has been uploaded yet.</p></div>"
                : cards.ToString();

            var html = $@"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""UTF-8"" />
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
<title>Download Latest Build</title>
<style>
    * {{ box-sizing: border-box; }}
    body {{
        margin: 0;
        min-height: 100vh;
        display: flex;
        flex-wrap: wrap;
        gap: 24px;
        align-items: center;
        justify-content: center;
        padding: 40px 16px;
        font-family: 'Segoe UI', Arial, sans-serif;
        background: linear-gradient(135deg, #1e3c72, #2a5298);
    }}
    .card {{
        background: #ffffff;
        border-radius: 16px;
        padding: 40px 48px;
        text-align: center;
        box-shadow: 0 20px 40px rgba(0,0,0,0.25);
        max-width: 380px;
    }}
    .icon {{ font-size: 48px; margin-bottom: 8px; }}
    .brand {{
        display: inline-block;
        background: #eaf0fb;
        color: #2a5298;
        font-size: 12px;
        font-weight: 700;
        text-transform: uppercase;
        letter-spacing: 0.5px;
        padding: 4px 12px;
        border-radius: 999px;
        margin-bottom: 8px;
    }}
    h1 {{
        font-size: 20px;
        color: #1e3c72;
        margin: 8px 0 4px;
        word-break: break-word;
    }}
    .date {{ color: #666; font-size: 14px; margin: 0 0 24px; }}
    .empty {{ color: #666; font-size: 16px; }}
    .btn {{
        display: inline-block;
        background: #2a5298;
        color: #fff;
        text-decoration: none;
        font-weight: 600;
        padding: 12px 32px;
        border-radius: 8px;
        transition: background 0.2s ease;
    }}
    .btn:hover {{ background: #1e3c72; }}
</style>
</head>
<body>
{bodyContent}
</body>
</html>";

            return Content(html, "text/html; charset=utf-8");
        }
    }
}
