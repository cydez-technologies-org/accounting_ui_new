using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SubscriptionController : ControllerBase
    {
        private readonly ISubscriptionService _subscriptionService;
        private readonly ApplicationDbContext _context;

        public SubscriptionController(
            ISubscriptionService subscriptionService,
            ApplicationDbContext context)
        {
            _subscriptionService = subscriptionService;
            _context = context;
        }

        /// <summary>
        /// Check subscription status for the currently logged-in user.
        /// Works for any role: Administrator, Manager, or Staff.
        /// Resolves through StoreUser → StoreId to find the store's subscription.
        /// </summary>
        [Authorize]
        [HttpGet("check")]
        public async Task<IActionResult> CheckMySubscription()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("UserId");

                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { error = "User ID not found in token" });

                var status = await _subscriptionService.CheckSubscriptionForAnyUserAsync(userId);
                return Ok(status);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription status for the current user's branch/store.
        /// Resolves branch-level first, falls back to store-level.
        /// </summary>
        [Authorize]
        [HttpGet("status")]
        public async Task<IActionResult> GetMyStoreSubscriptionStatus()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("UserId");

                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { error = "User ID not found in token" });

                var storeUser = await _context.StoreUsers
                    .FirstOrDefaultAsync(su => su.UserId == userId);

                if (storeUser == null)
                {
                    var directStatus = await _subscriptionService.GetSubscriptionStatusAsync(userId);
                    return Ok(directStatus);
                }

                // Branch-level first
                if (storeUser.BranchId.HasValue)
                {
                    var branchStatus = await _subscriptionService.GetSubscriptionStatusByBranchIdAsync(storeUser.BranchId.Value);
                    return Ok(branchStatus);
                }

                var status = await _subscriptionService.GetSubscriptionStatusByStoreIdAsync(storeUser.StoreId);
                return Ok(status);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription status for a specific branch.
        /// </summary>
        [Authorize]
        [HttpGet("status/branch/{branchId}")]
        public async Task<IActionResult> GetBranchSubscriptionStatus(int branchId)
        {
            try
            {
                var status = await _subscriptionService.GetSubscriptionStatusByBranchIdAsync(branchId);
                return Ok(status);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription status for a specific administrator user (legacy – direct userId lookup).
        /// </summary>
        [Authorize]
        [HttpGet("status/{userId}")]
        public async Task<IActionResult> GetSubscriptionStatus(string userId)
        {
            try
            {
                var status = await _subscriptionService.GetSubscriptionStatusAsync(userId);
                return Ok(status);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription history for the current user's branch/store.
        /// </summary>
        [Authorize]
        [HttpGet("history")]
        public async Task<IActionResult> GetMyStoreSubscriptionHistory()
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("UserId");

                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { error = "User ID not found in token" });

                var storeUser = await _context.StoreUsers
                    .FirstOrDefaultAsync(su => su.UserId == userId);

                if (storeUser == null)
                {
                    var directHistory = await _subscriptionService.GetSubscriptionHistoryAsync(userId);
                    return Ok(directHistory);
                }

                // Branch-level first
                if (storeUser.BranchId.HasValue)
                {
                    var branchHistory = await _subscriptionService.GetSubscriptionHistoryByBranchIdAsync(storeUser.BranchId.Value);
                    return Ok(branchHistory);
                }

                var history = await _subscriptionService.GetSubscriptionHistoryByStoreIdAsync(storeUser.StoreId);
                return Ok(history);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription history for a specific user (legacy).
        /// </summary>
        [Authorize]
        [HttpGet("history/{userId}")]
        public async Task<IActionResult> GetSubscriptionHistory(string userId)
        {
            try
            {
                var history = await _subscriptionService.GetSubscriptionHistoryAsync(userId);
                return Ok(history);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Get subscription history for a specific branch (all statuses).
        /// </summary>
        [Authorize]
        [HttpGet("history/branch/{branchId}")]
        public async Task<IActionResult> GetBranchSubscriptionHistory(int branchId)
        {
            try
            {
                var history = await _subscriptionService.GetSubscriptionHistoryByBranchIdAsync(branchId);
                return Ok(history);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
