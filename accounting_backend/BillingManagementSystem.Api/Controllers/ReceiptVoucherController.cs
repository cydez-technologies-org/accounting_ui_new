using BillingManagementSystem.Application.Dtos.ReceiptVoucher;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ReceiptVoucherController : ControllerBase
    {
        private readonly IReceiptVoucherService _receiptVoucherService;

        public ReceiptVoucherController(IReceiptVoucherService receiptVoucherService)
        {
            _receiptVoucherService = receiptVoucherService;
        }

        /// <summary>
        /// Get all receipt vouchers
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReceiptVoucherDto>>> GetAll()
        {
            var vouchers = await _receiptVoucherService.GetAllAsync();
            return Ok(vouchers);
        }

        /// <summary>
        /// Get receipt voucher by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<ReceiptVoucherDto>> GetById(int id)
        {
            var voucher = await _receiptVoucherService.GetByIdAsync(id);
            if (voucher == null)
                return NotFound();

            return Ok(voucher);
        }

        /// <summary>
        /// Get receipt vouchers by date range
        /// </summary>
        [HttpGet("by-date-range")]
        public async Task<ActionResult<IEnumerable<ReceiptVoucherDto>>> GetByDateRange(
            [FromQuery] DateTime startDate,
            [FromQuery] DateTime endDate)
        {
            var vouchers = await _receiptVoucherService.GetByDateRangeAsync(startDate, endDate);
            return Ok(vouchers);
        }

        /// <summary>
        /// Create a new receipt voucher
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ReceiptVoucherDto>> Create([FromBody] CreateReceiptVoucherDto dto)
        {
            try
            {
                var created = await _receiptVoucherService.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.ReceiptVoucherId }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Update a receipt voucher
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdateReceiptVoucherDto dto)
        {
            try
            {
                var result = await _receiptVoucherService.UpdateAsync(id, dto);
                if (!result)
                    return NotFound();

                var voucher = await _receiptVoucherService.GetByIdAsync(id);
                return Ok(new { message = "Receipt voucher updated successfully", VoucherNo = voucher?.VoucherNo ?? "" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a receipt voucher
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var voucher = await _receiptVoucherService.GetByIdAsync(id);
            var result = await _receiptVoucherService.DeleteAsync(id);
            if (!result)
                return NotFound();

            return Ok(new { message = "Receipt voucher deleted successfully", VoucherNo = voucher?.VoucherNo ?? "" });
        }
    }
}
