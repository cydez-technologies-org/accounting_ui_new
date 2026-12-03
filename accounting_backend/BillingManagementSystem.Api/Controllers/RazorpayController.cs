using BillingManagementSystem.Application.Dtos.Razorpay;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RazorpayController : ControllerBase
    {
        private readonly RazorpayService _razorpayService;

        public RazorpayController(RazorpayService razorpayService)
        {
            _razorpayService = razorpayService;
        }

        /// <summary>
        /// Create a Razorpay subscription order. Requires authentication.
        /// The user's StoreId is resolved server-side from the JWT token.
        /// Any store user (Admin, Manager, Staff) can initiate payment.
        /// </summary>
        [Authorize]
        [HttpPost("create-subscription-order")]
        public async Task<IActionResult> CreateSubscriptionOrder([FromBody] CreateSubscriptionOrderDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? User.FindFirstValue("UserId");

            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { error = "User ID not found in token" });

            var response = await _razorpayService.CreateOrderAsync(dto, userId);
            return Ok(response);
        }

        /// <summary>
        /// Verify Razorpay payment signature and auto-activate subscription.
        /// No auth needed — Razorpay callback may not carry JWT.
        /// StoreId was already stored on the order during creation.
        /// </summary>
        [HttpPost("verify-subscription-payment")]
        public async Task<IActionResult> VerifySubscriptionPayment([FromBody] VerifySubscriptionPaymentDto dto)
        {
            var result = await _razorpayService.VerifyPaymentAsync(dto);
            return Ok(result);
        }

        [HttpGet("subscription-payment-success/{orderId}")]
        public async Task<IActionResult> SubscriptionPaymentSuccess(string orderId)
        {
            var result = await _razorpayService.PaymentSuccessAsync(orderId);
            return Ok(result);
        }
    }

    public class CreateOrderRequest
    {
        public int Amount { get; set; } // In rupees
        public string? Receipt { get; set; }
    }

    public class VerifyPaymentRequest
    {
        public string OrderId { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string Signature { get; set; } = string.Empty;
    }
}
