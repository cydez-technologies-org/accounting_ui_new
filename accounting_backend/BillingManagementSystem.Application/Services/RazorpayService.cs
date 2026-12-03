using BillingManagementSystem.Application.Dtos.Razorpay;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Razorpay.Api;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class RazorpayService
    {
        private readonly RazorpayClient _client;
        private readonly string _keySecret;
        private readonly IRazorpayOrderRepository _orderRepo;
        private readonly ISubscriptionService _subscriptionService;
        private readonly ApplicationDbContext _context;

        public RazorpayService(
            IConfiguration config,
            IRazorpayOrderRepository orderRepo,
            ISubscriptionService subscriptionService,
            ApplicationDbContext context)
        {
            var keyId = config["Razorpay:KeyId"] ?? "";
            _keySecret = config["Razorpay:KeySecret"] ?? "";
            _client = new RazorpayClient(keyId, _keySecret);
            _orderRepo = orderRepo;
            _subscriptionService = subscriptionService;
            _context = context;
        }

        /// <summary>
        /// Creates a Razorpay order. Each branch has its own independent subscription.
        /// Resolves StoreId from the Branch so the order is tied to a specific branch.
        /// </summary>
        public async Task<object> CreateOrderAsync(CreateSubscriptionOrderDto dto, string userId)
        {
            // Validate required fields
            if (!dto.PlanId.HasValue)
                throw new ArgumentException("PlanId is required to create a subscription order.");

            if (!dto.BranchId.HasValue)
                throw new ArgumentException("BranchId is required to create a subscription order.");

            // Resolve StoreId from the branch (branch-wise subscription)
            var branch = await _context.Branches
                .FirstOrDefaultAsync(b => b.Id == dto.BranchId.Value);

            if (branch == null)
                throw new InvalidOperationException($"Branch with ID {dto.BranchId.Value} not found.");

            if (!branch.StoreId.HasValue)
                throw new InvalidOperationException($"Branch {dto.BranchId.Value} is not associated with any store.");

            int? storeId = branch.StoreId;

            var options = new Dictionary<string, object>
            {
                { "amount", dto.Amount * 100 },
                { "currency", "INR" },
                { "receipt", dto.Receipt ?? Guid.NewGuid().ToString() },
                { "payment_capture", 1 }
            };

            var razorpayOrder = _client.Order.Create(options);

            var order = new RazorpayOrder
            {
                RazorpayOrderId = razorpayOrder["id"].ToString(),
                Amount = (int)razorpayOrder["amount"],
                Currency = razorpayOrder["currency"].ToString(),
                Receipt = razorpayOrder["receipt"]?.ToString(),
                Status = razorpayOrder["status"]?.ToString(),
                CreatedAt = DateTimeHelper.IndianNow,
                UserId = userId,
                StoreId = storeId,
                PlanId = dto.PlanId,
                BranchId = dto.BranchId,
                DeviceId = dto.DeviceId
            };
            await _orderRepo.AddAsync(order);

            return new
            {
                id = order.RazorpayOrderId,
                amount = order.Amount,
                currency = order.Currency,
                receipt = order.Receipt,
                status = order.Status,
                branchId = order.BranchId
            };
        }

        public async Task<object> VerifyPaymentAsync(VerifySubscriptionPaymentDto dto)
        {
            var order = await _orderRepo.GetByRazorpayOrderIdAsync(dto.OrderId);
            if (order == null)
                return new { verified = false, error = "Order not found" };

            // IDEMPOTENCY: If order is already paid, try to return/create subscription
            if (order.Status == "paid")
            {
                return await TryActivateFromOrder(order, alreadyProcessed: true);
            }

            var attributes = new Dictionary<string, string>
            {
                { "razorpay_order_id", dto.OrderId },
                { "razorpay_payment_id", dto.PaymentId },
                { "razorpay_signature", dto.Signature }
            };

            try
            {
                Utils.verifyPaymentSignature(attributes);
            }
            catch
            {
                return new { verified = false, error = "Invalid payment signature" };
            }

            // Update payment info
            order.PaymentId = dto.PaymentId;
            order.Signature = dto.Signature;
            order.Status = "paid";
            order.PaidAt = DateTimeHelper.IndianNow;
            await _orderRepo.UpdateAsync(order);

            return await TryActivateFromOrder(order, alreadyProcessed: false);
        }

        /// <summary>
        /// Attempts to activate a subscription from a paid order.
        /// Used by both verify-payment and retry-activation flows.
        /// Branch-wise: BranchId is required for activation.
        /// </summary>
        private async Task<object> TryActivateFromOrder(RazorpayOrder order, bool alreadyProcessed)
        {
            if (!order.PlanId.HasValue || !order.BranchId.HasValue || !order.StoreId.HasValue || string.IsNullOrEmpty(order.UserId))
            {
                return new
                {
                    verified = true,
                    subscriptionActivated = false,
                    alreadyProcessed,
                    reason = $"Missing required data on order - PlanId: {order.PlanId}, BranchId: {order.BranchId}, StoreId: {order.StoreId}, UserId: {(string.IsNullOrEmpty(order.UserId) ? "null" : "present")}"
                };
            }

            try
            {
                // ActivateSubscriptionAsync is idempotent - won't create duplicates
                var subscription = await _subscriptionService.ActivateSubscriptionAsync(
                    order.UserId,
                    order.StoreId.Value,
                    order.PlanId.Value,
                    order.RazorpayOrderId,
                    order.BranchId,
                    order.DeviceId);

                return new { verified = true, subscriptionActivated = true, alreadyProcessed, subscription };
            }
            catch (Exception ex)
            {
                return new { verified = true, subscriptionActivated = false, alreadyProcessed, subscriptionError = ex.Message };
            }
        }

        public async Task<SubscriptionPaymentSuccessDto> PaymentSuccessAsync(string orderId)
        {
            var order = await _orderRepo.GetByRazorpayOrderIdAsync(orderId);
            return new SubscriptionPaymentSuccessDto { OrderId = orderId, Status = order?.Status ?? "unknown" };
        }
    }
}
