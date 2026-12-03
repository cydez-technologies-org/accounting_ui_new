using BillingManagementSystem.Application.Dtos.StockAdjustment;
using BillingManagementSystem.Application.Services.StockAdjustment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/stock-adjustment")]
    public class StockAdjustmentController : ControllerBase
    {
        private readonly IStockAdjustmentService _service;

        public StockAdjustmentController(IStockAdjustmentService service)
        {
            _service = service;
        }

        private int? GetStoreId() => 
            int.TryParse(User.FindFirst("StoreId")?.Value, out var storeId) ? storeId : null;

        private int? GetBranchId() => 
            int.TryParse(User.FindFirst("BranchId")?.Value, out var branchId) ? branchId : null;

        private int GetUserId() =>
            int.TryParse(User.FindFirst("UserId")?.Value, out var userId) ? userId : 0;

        [HttpGet("list")]
        public async Task<ActionResult<List<StockAdjustmentListDto>>> GetList()
        {
            var result = await _service.GetStockListAsync(GetStoreId(), GetBranchId());
            return Ok(result);
        }

        [HttpPost("save")]
        public async Task<ActionResult> Save([FromBody] SaveStockAdjustmentRequest request)
        {
            await _service.SaveAdjustmentAsync(request, GetStoreId(), GetBranchId(), GetUserId());
            return Ok(new { message = "Stock adjustment saved successfully" });
        }

        [HttpGet("history")]
        public async Task<ActionResult<List<StockAdjustmentHistoryDto>>> GetHistory(
            [FromQuery] DateTime? fromDate, 
            [FromQuery] DateTime? toDate)
        {
            var result = await _service.GetHistoryAsync(GetStoreId(), GetBranchId(), fromDate, toDate);
            return Ok(result);
        }
    }
}
