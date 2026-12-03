using BillingManagementSystem.Application.Dtos.Quotation;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class QuotationController : ControllerBase
    {
        private readonly IQuotationService _service;
        public QuotationController(IQuotationService service)
        {
            _service = service;
        }

        [HttpPost("add")]
        public async Task<IActionResult> Create([FromBody] CreateQuotationDto dto)
        {
            try
            {
                var id = await _service.CreateQuotationAsync(dto);
                
                // Send email to customer after creating quotation
                var emailSent = await _service.SendQuotationEmailAsync(id);
                
                return Ok(new { 
                    quotationId = id, 
                    message = "Quotation created successfully",
                    emailSent = emailSent
                });
            }
            catch (System.Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPost("send-email/{id}")]
        public async Task<IActionResult> SendEmail(int id)
        {
            try
            {
                var sent = await _service.SendQuotationEmailAsync(id);
                if (sent)
                    return Ok(new { message = "Email sent successfully" });
                else
                    return BadRequest(new { message = "Failed to send email. Customer may not have a valid email address." });
            }
            catch (System.Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Get(int id)
        {
            var quotation = await _service.GetQuotationAsync(id);
            if (quotation == null) return NotFound();
            return Ok(quotation);
        }

        [HttpPut("update")]
        public async Task<IActionResult> Update([FromBody] UpdateQuotationDto dto)
        {
            try
            {
                var quotation = await _service.UpdateQuotationAsync(dto);
                return Ok(new { quotation, message = "Quotation updated successfully" });
            }
            catch (System.Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int page = 1,
            [FromQuery][Range(1, 100)] int pageSize = 20,
            [FromQuery] bool? isConverted = null,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            var result = await _service.GetQuotationsPaginatedAsync(page, pageSize, isConverted, search, branchId, fromDate, toDate);
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var q = await _service.GetQuotationAsync(id);
                await _service.DeleteQuotationAsync(id);
                return Ok(new { message = "Quotation deleted successfully", QuotationNo = q?.QuotationNo ?? "" });
            }
            catch (System.Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}
