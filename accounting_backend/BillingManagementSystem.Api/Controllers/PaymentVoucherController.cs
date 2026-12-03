using BillingManagementSystem.Application.Dtos.PaymentVoucher;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PaymentVoucherController : ControllerBase
    {
        private readonly IPaymentVoucherService _paymentVoucherService;

        public PaymentVoucherController(IPaymentVoucherService paymentVoucherService)
        {
            _paymentVoucherService = paymentVoucherService;
        }

        /// <summary>
        /// Get all payment vouchers
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PaymentVoucherDto>>> GetAll()
        {
            var vouchers = await _paymentVoucherService.GetAllAsync();
            return Ok(vouchers);
        }

        /// <summary>
        /// Get payment voucher by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<PaymentVoucherDto>> GetById(int id)
        {
            var voucher = await _paymentVoucherService.GetByIdAsync(id);
            if (voucher == null)
                return NotFound();

            return Ok(voucher);
        }

        /// <summary>
        /// Get payment vouchers by date range
        /// </summary>
        [HttpGet("by-date-range")]
        public async Task<ActionResult<IEnumerable<PaymentVoucherDto>>> GetByDateRange(
            [FromQuery] DateTime startDate,
            [FromQuery] DateTime endDate)
        {
            var vouchers = await _paymentVoucherService.GetByDateRangeAsync(startDate, endDate);
            return Ok(vouchers);
        }

        /// <summary>
        /// Create a new payment voucher
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<PaymentVoucherDto>> Create([FromBody] CreatePaymentVoucherDto dto)
        {
            try
            {
                var created = await _paymentVoucherService.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.PaymentVoucherId }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Update a payment voucher
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdatePaymentVoucherDto dto)
        {
            try
            {
                var result = await _paymentVoucherService.UpdateAsync(id, dto);
                if (!result)
                    return NotFound();

                var voucher = await _paymentVoucherService.GetByIdAsync(id);
                return Ok(new { message = "Payment voucher updated successfully", VoucherNo = voucher?.VoucherNo ?? "" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a payment voucher
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var voucher = await _paymentVoucherService.GetByIdAsync(id);
            var result = await _paymentVoucherService.DeleteAsync(id);
            if (!result)
                return NotFound();

            return Ok(new { message = "Payment voucher deleted successfully", VoucherNo = voucher?.VoucherNo ?? "" });
        }
    }
}
