using BillingManagementSystem.Application.Dtos.Account;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize(Roles = "Administrator,Manager")]
    [ApiController]
    [Route("api/[controller]")]
    public class WaiterController(IAccountService accountService) : ControllerBase
    {
        /// <summary>
        /// Get all waiters for the current store.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetWaiters()
        {
            var waiters = await accountService.GetUsersAsync("Waiter");
            return Ok(waiters);
        }

        /// <summary>
        /// Create a new waiter user for the current store.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateWaiter([FromBody] CreateWaiterDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var registerDto = new RegisterDto
            {
                FullName = dto.FullName,
                Email = dto.Email,
                Password = dto.Password,
                ConfirmPassword = dto.Password,
                Phone = dto.Phone,
                Role = "Waiter",
                BranchId = dto.BranchId
            };

            var (succeeded, errors) = await accountService.RegisterAsync(registerDto);
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = "Waiter created successfully." });
        }

        /// <summary>
        /// Toggle a waiter's active/inactive status.
        /// </summary>
        [HttpPut("{userId}/toggle")]
        public async Task<IActionResult> ToggleStatus(string userId)
        {
            var (succeeded, message, isActive) = await accountService.ToggleUserStatusAsync(userId);
            if (!succeeded)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message, IsActive = isActive });
        }
    }
}
