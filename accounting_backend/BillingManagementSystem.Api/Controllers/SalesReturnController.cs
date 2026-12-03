using BillingManagementSystem.Application.Dtos.SalesReturn;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class SalesReturnController : ControllerBase
    {
        private readonly ISalesReturnService _service;
        public SalesReturnController(ISalesReturnService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _service.GetAllAsync();
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _service.GetByIdAsync(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpGet("invoice/{**billNo}")]
        public async Task<IActionResult> GetInvoiceByBillNo(string billNo)
        {
            var result = await _service.GetInvoiceByBillNoAsync(billNo);
            if (result == null) return NotFound(new { message = $"Invoice with BillNo '{billNo}' not found" });
            return Ok(result);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateSalesReturnDto dto)
        {
            try
            {
                var result = await _service.CreateBulkAsync(dto);
                return Ok(result);
            }
            catch (System.Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut]
        public async Task<IActionResult> Update([FromBody] UpdateSalesReturnDto dto)
        {
            var result = await _service.UpdateAsync(dto);
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var sr = await _service.GetByIdAsync(id);
                await _service.DeleteAsync(id);
                return Ok(new { message = "Sales return deleted successfully", ReturnNumber = sr?.ReturnNumber ?? "" });
            }
            catch (System.Exception ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }
    }
}
