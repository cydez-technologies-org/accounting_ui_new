using BillingManagementSystem.Application.Dtos.OpeningStock;
using BillingManagementSystem.Application.Services.OpeningStock;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/opening-stock")]
    public class OpeningStockController : ControllerBase
    {
        private readonly IOpeningStockService _service;

        public OpeningStockController(IOpeningStockService service)
        {
            _service = service;
        }

        private int? GetStoreId() => 
            int.TryParse(User.FindFirst("StoreId")?.Value, out var storeId) ? storeId : null;

        private int? GetBranchId() => 
            int.TryParse(User.FindFirst("BranchId")?.Value, out var branchId) ? branchId : null;

        [HttpGet("list")]
        public async Task<ActionResult<List<OpeningStockDto>>> GetList()
        {
            var result = await _service.GetOpeningStockListAsync(GetStoreId(), GetBranchId());
            return Ok(result);
        }

        [HttpPost("import")]
        public async Task<ActionResult> Import(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { error = "No file uploaded" });

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            await _service.ImportOpeningStockAsync(ms.ToArray(), file.FileName, GetStoreId(), GetBranchId());
            return Ok(new { message = "Import successful" });
        }

        [HttpPost("save")]
        public async Task<ActionResult> Save([FromBody] SaveOpeningStockRequest request)
        {
            await _service.SaveOpeningStockAsync(request, GetStoreId(), GetBranchId());
            return Ok(new { message = "Opening stock saved and locked" });
        }

        [HttpGet("status")]
        public async Task<ActionResult<bool>> GetStatus()
        {
            var isLocked = await _service.GetOpeningStockStatusAsync(GetStoreId(), GetBranchId());
            return Ok(isLocked);
        }

        [HttpPost("adjust")]
        public async Task<ActionResult> Adjust([FromBody] SaveOpeningStockRequest request)
        {
            await _service.AdjustOpeningStockAsync(request, GetStoreId(), GetBranchId());
            return Ok(new { message = "Opening stock adjusted" });
        }

        [HttpGet("template")]
        public async Task<ActionResult> DownloadTemplate()
        {
            var bytes = await _service.ExportTemplateAsync(GetStoreId(), GetBranchId());
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "opening_stock_template.xlsx");
        }
    }
}
