using BillingManagementSystem.Application.Dtos.Distributor;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResetPasswordDto = BillingManagementSystem.Application.Dtos.Distributor.ResetPasswordDto;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin")]
    public class DistributorController : ControllerBase
    {
        private readonly IDistributorService _distributorService;
        private readonly ApplicationDbContext _context;

        public DistributorController(IDistributorService distributorService, ApplicationDbContext context)
        {
            _distributorService = distributorService;
            _context = context;
        }

        /// <summary>
        /// Get all distributors (Only for SuperAdmin)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAllDistributors()
        {
            var distributors = await _distributorService.GetAllDistributorsAsync();
            return Ok(distributors);
        }

        /// <summary>
        /// Get distributor by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetDistributorById(int id)
        {
            var distributor = await _distributorService.GetDistributorByIdAsync(id);
            if (distributor == null)
                return NotFound(new { Message = "Distributor not found" });

            return Ok(distributor);
        }

        /// <summary>
        /// Create a new distributor with admin account
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateDistributor([FromForm] CreateDistributorDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, message, distributorId) = await _distributorService.CreateDistributorAsync(dto);

            if (!succeeded)
                return BadRequest(new { Message = message });

            return CreatedAtAction(
                nameof(GetDistributorById),
                new { id = distributorId },
                new { Message = message, DistributorId = distributorId });
        }

        /// <summary>
        /// Update distributor details
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateDistributor(int id, [FromForm] UpdateDistributorDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, message) = await _distributorService.UpdateDistributorAsync(id, dto);

            if (!succeeded)
                return NotFound(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Delete distributor and associated admin account
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDistributor(int id)
        {
            var (succeeded, message) = await _distributorService.DeleteDistributorAsync(id);

            if (!succeeded)
                return NotFound(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Reset distributor password (For logged-in distributor)
        /// </summary>
        [HttpPost("reset-password")]
        [Authorize(Roles = "Distributor,Administrator")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
                return Unauthorized(new { Message = "User not authenticated" });

            var (succeeded, message) = await _distributorService.ResetDistributorPasswordAsync(userEmail, dto.NewPassword);

            if (!succeeded)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Get branding info for the current authenticated user's distributor
        /// </summary>
        [HttpGet("branding")]
        [Authorize]
        public async Task<IActionResult> GetBranding()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Ok(new { companyName = "Interface 360", logoUrl = (string?)null });

            // Check if user IS a distributor (by UserId)
            var distributor = await _context.Distributors
                .FirstOrDefaultAsync(d => d.UserId == userId);

            if (distributor != null)
            {
                return Ok(new { companyName = distributor.CompanyName, logoUrl = distributor.LogoUrl });
            }

            // Check DistributorId claim in JWT (set for Distributor and Dealer roles)
            var distributorIdClaim = User.FindFirst("DistributorId")?.Value;
            if (!string.IsNullOrEmpty(distributorIdClaim) && int.TryParse(distributorIdClaim, out var distId))
            {
                var dist = await _context.Distributors
                    .FirstOrDefaultAsync(d => d.Id == distId);

                if (dist != null)
                {
                    return Ok(new { companyName = dist.CompanyName, logoUrl = dist.LogoUrl });
                }
            }

            // Fallback: check if user is a dealer via email
            var userEmail = User.Identity?.Name;
            if (!string.IsNullOrEmpty(userEmail))
            {
                var dealer = await _context.Dealers
                    .FirstOrDefaultAsync(d => d.Email == userEmail && d.DistributorId.HasValue);

                if (dealer != null && dealer.DistributorId.HasValue)
                {
                    var dist = await _context.Distributors
                        .FirstOrDefaultAsync(d => d.Id == dealer.DistributorId.Value);

                    if (dist != null)
                    {
                        return Ok(new { companyName = dist.CompanyName, logoUrl = dist.LogoUrl });
                    }
                }
            }

            // Fallback: store-level users (Administrator, Manager, Staff) via DealerUserAssignment
            var dealerAssignment = await _context.DealerUserAssignments
                .Where(dua => dua.UserId == userId)
                .Select(dua => dua.DealerId)
                .FirstOrDefaultAsync();

            if (dealerAssignment > 0)
            {
                var dealerForBranding = await _context.Dealers
                    .FirstOrDefaultAsync(d => d.Id == dealerAssignment && d.DistributorId.HasValue);

                if (dealerForBranding != null && dealerForBranding.DistributorId.HasValue)
                {
                    var dist = await _context.Distributors
                        .FirstOrDefaultAsync(d => d.Id == dealerForBranding.DistributorId.Value);

                    if (dist != null)
                    {
                        return Ok(new { companyName = dist.CompanyName, logoUrl = dist.LogoUrl });
                    }
                }
            }

            return Ok(new { companyName = "Interface 360", logoUrl = (string?)null });
        }
    }
}
