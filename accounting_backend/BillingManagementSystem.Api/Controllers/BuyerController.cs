using BillingManagementSystem.Application.Dtos.Account;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BuyerController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IJwtTokenService jwtTokenService,
        IWhatsAppSender whatsAppSender,
        ApplicationDbContext context,
        ITenantService tenantService) : ControllerBase
    {
        private const string BuyerRole = "Buyer";

        // ────────────────────────────────────────────
        //  POST /api/Buyer/send-otp
        // ────────────────────────────────────────────
        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOtp([FromBody] BuyerSendOtpDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Check if this phone is already registered
            var existingUser = await context.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == dto.MobileNumber);

            if (existingUser != null)
                return Conflict(new { Message = "This mobile number is already registered. Please login." });

            // Invalidate previous unused OTPs for this phone
            var otpKey = dto.MobileNumber + "@buyer.otp";
            var oldOtps = await context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed)
                .ToListAsync();
            foreach (var old in oldOtps)
                old.IsUsed = true;

            // Generate 6-digit OTP
            var otp = Random.Shared.Next(100000, 999999).ToString();
            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());

            context.EmailOtps.Add(new EmailOtp
            {
                Email = otpKey,
                Otp = otp,
                ExpiresAt = istNow.AddMinutes(10),
                CreatedAt = istNow
            });
            await context.SaveChangesAsync();

            // Send OTP via WhatsApp
            var userName = string.IsNullOrWhiteSpace(dto.FullName) ? "User" : dto.FullName;
            var sent = await whatsAppSender.SendOtpAsync(dto.MobileNumber, userName, otp);

            if (!sent)
                return StatusCode(500, new { Message = "Failed to send OTP. Please try again." });

            return Ok(new { Message = "OTP sent successfully to your WhatsApp." });
        }

        // ────────────────────────────────────────────
        //  POST /api/Buyer/register
        // ────────────────────────────────────────────
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] BuyerRegisterDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Verify OTP
            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());
            var otpKey = dto.MobileNumber + "@buyer.otp";

            var otpRecord = await context.EmailOtps
                .Where(o => o.Email == otpKey && o.Otp == dto.Otp && !o.IsUsed)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otpRecord == null)
                return BadRequest(new { Message = "Invalid OTP. Please try again." });

            if (otpRecord.ExpiresAt < istNow)
                return BadRequest(new { Message = "OTP has expired. Please request a new one." });

            // Mark OTP as used
            otpRecord.IsUsed = true;

            // Check if phone already registered as a Buyer
            var existingUser = await context.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == dto.MobileNumber);

            if (existingUser != null)
            {
                var roles = await userManager.GetRolesAsync(existingUser);
                if (roles.Contains(BuyerRole))
                {
                    await context.SaveChangesAsync();
                    return BadRequest(new { Message = "This mobile number is already registered as a buyer. Please login." });
                }
            }

            // Ensure Buyer role exists
            if (!await roleManager.RoleExistsAsync(BuyerRole))
                await roleManager.CreateAsync(new IdentityRole(BuyerRole));

            // Create ApplicationUser
            var user = new ApplicationUser
            {
                UserName = dto.MobileNumber,
                PhoneNumber = dto.MobileNumber,
                Email = dto.Email,
                FullName = dto.FullName,
                IsActive = true,
                CreatedAt = istNow
            };

            var result = await userManager.CreateAsync(user, dto.Password);
            if (!result.Succeeded)
            {
                await context.SaveChangesAsync();
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
            }

            // Assign Buyer role
            await userManager.AddToRoleAsync(user, BuyerRole);

            // Check if existing Customer records match this mobile number
            // Link them to this buyer account
            var matchingCustomers = await context.Customers
                .Where(c => c.MobileNumber == dto.MobileNumber && c.BuyerUserId == null)
                .ToListAsync();

            foreach (var customer in matchingCustomers)
            {
                customer.BuyerUserId = user.Id;
            }

            await context.SaveChangesAsync();

            // Generate tokens for auto-login after registration
            var accessToken = jwtTokenService.GenerateAccessToken(user, new List<string> { BuyerRole }, null, null, null);
            var refreshToken = jwtTokenService.GenerateRefreshToken();
            var refreshTokenExpiry = istNow.AddDays(30);

            context.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                Token = refreshToken,
                ExpiresAt = refreshTokenExpiry,
                CreatedAt = istNow
            });
            await context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Buyer registered successfully.",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                Role = BuyerRole,
                FullName = user.FullName,
                MobileNumber = dto.MobileNumber,
                LinkedCustomerCount = matchingCustomers.Count
            });
        }

        // ────────────────────────────────────────────
        //  POST /api/Buyer/login
        // ────────────────────────────────────────────
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await context.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == dto.PhoneNumber);

            if (user == null)
                return Unauthorized(new { Message = "Invalid credentials." });

            if (!user.IsActive)
                return Unauthorized(new { Message = "Account is deactivated." });

            // Verify this user is a Buyer
            var roles = await userManager.GetRolesAsync(user);
            if (!roles.Contains(BuyerRole))
                return Unauthorized(new { Message = "Invalid credentials." });

            // Check password
            var passwordValid = await userManager.CheckPasswordAsync(user, dto.Password);
            if (!passwordValid)
                return Unauthorized(new { Message = "Invalid credentials." });

            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());

            // Generate tokens
            var accessToken = jwtTokenService.GenerateAccessToken(user, roles.ToList(), null, null, null);
            var refreshToken = jwtTokenService.GenerateRefreshToken();

            context.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                Token = refreshToken,
                ExpiresAt = istNow.AddDays(30),
                CreatedAt = istNow
            });
            await context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Login successful.",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                Role = BuyerRole,
                FullName = user.FullName,
                MobileNumber = user.PhoneNumber
            });
        }

        // ────────────────────────────────────────────
        //  PUT /api/Buyer/change-password
        // ────────────────────────────────────────────
        [HttpPut("change-password")]
        [Authorize(Roles = "Buyer")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                         ?? User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var user = await userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound(new { Message = "Buyer not found." });

            var result = await userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
            if (!result.Succeeded)
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });

            return Ok(new { Message = "Password changed successfully." });
        }

        // ────────────────────────────────────────────
        //  GET /api/Buyer/profile
        // ────────────────────────────────────────────
        [HttpGet("profile")]
        [Authorize(Roles = "Buyer")]
        public async Task<IActionResult> GetProfile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                         ?? User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var user = await context.Users
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
                return NotFound(new { Message = "Buyer profile not found." });

            return Ok(new
            {
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                MobileNumber = user.PhoneNumber,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }
    }
}
