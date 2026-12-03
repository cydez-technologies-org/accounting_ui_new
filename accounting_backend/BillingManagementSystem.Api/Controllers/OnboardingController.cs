using BillingManagementSystem.Application.Dtos.Account;
using BillingManagementSystem.Application.Dtos.Onboarding;
using BillingManagementSystem.Application.Dtos.Store;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Orchestrates user registration: send OTP → verify OTP + create user + store.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class OnboardingController(
        IAccountService accountService,
        IStoreService storeService,
        IEmailSender emailSender,
        IWhatsAppSender whatsAppSender,
        ISubscriptionService subscriptionService,
        ApplicationDbContext context,
        ITenantService tenantService) : ControllerBase
    {
        // ────────────────────────────────────────────
        //  POST /api/Onboarding/send-otp
        // ────────────────────────────────────────────

        /// <summary>
        /// Sends a 6-digit OTP to the given email address.
        /// Valid for 10 minutes. Call this before create-user-and-store.
        /// </summary>
        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOtp([FromBody] SendOtpDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Check if email and/or phone are already registered
            var existingUser = await accountService.FindByEmailAsync(dto.Email);
            var emailExists = existingUser != null;
            var phoneExists = !string.IsNullOrWhiteSpace(dto.Phone) &&
                              await context.Users.AnyAsync(u => u.PhoneNumber == dto.Phone);

            if (emailExists && phoneExists)
                return BadRequest(new { Message = "This phone Number And Email number is already registered." });
            if (emailExists)
                return BadRequest(new { Message = "This email is already registered." });
            if (phoneExists)
                return BadRequest(new { Message = "This phone number is already registered." });

            // Invalidate any previous unused OTPs for this email
            var oldOtps = await context.EmailOtps
                .Where(o => o.Email == dto.Email && !o.IsUsed)
                .ToListAsync();
            foreach (var old in oldOtps)
                old.IsUsed = true;

            // Generate 6-digit OTP
            var otp = Random.Shared.Next(100000, 999999).ToString();

            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());

            var formattedPhone = !string.IsNullOrWhiteSpace(dto.CountryCode)
                ? dto.CountryCode.TrimStart('+') + dto.Phone.TrimStart('0')
                : WhatsAppSender.FormatPhoneNumber(dto.Phone, dto.Country);

            var entity = new EmailOtp
            {
                Email = dto.Email,
                Phone = formattedPhone,
                Otp = otp,
                ExpiresAt = istNow.AddMinutes(10),
                CreatedAt = istNow
            };
            context.EmailOtps.Add(entity);
            await context.SaveChangesAsync();

            var userName = string.IsNullOrWhiteSpace(dto.FullName) ? "User" : dto.FullName;

            // Fire-and-forget: send OTP via WhatsApp and Email without blocking the response
            var emailSubject = $"{otp} is your Billing Management verification code";
            var emailBody = $"<p>Hi {userName},</p><p>Your verification code is: <strong>{otp}</strong></p><p>This code expires in 10 minutes. If you did not request this, please ignore this email.</p>";

            var isIndia = string.Equals(dto.Country, "IN", StringComparison.OrdinalIgnoreCase);

            // Send WhatsApp and Email in parallel background tasks
            if (isIndia)
                _ = Task.Run(async () => { try { await whatsAppSender.SendOtpAsync(dto.Phone, userName, otp, dto.CountryCode ?? dto.Country); } catch { } });
            _ = Task.Run(async () => { try { await emailSender.SendEmailAsync(dto.Email, emailSubject, emailBody); } catch { } });

            var message = isIndia
                ? "OTP sent successfully to your WhatsApp and Email."
                : "OTP sent successfully to your Email.";

            return Ok(new { Message = message });
        }

        // ────────────────────────────────────────────
        //  POST /api/Onboarding/create-user-and-store
        // ────────────────────────────────────────────

        /// <summary>
        /// Creates a user (Administrator/Manager) and their store.
        /// Requires a valid OTP that was previously sent to the email.
        /// </summary>
        /// <remarks>
        /// Content-Type: multipart/form-data. Branches use Branches[0].BranchName style.
        /// </remarks>
        [HttpPost("create-user-and-store")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> CreateUserAndStore([FromForm] CreateUserAndStoreDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (dto.Role != "Administrator" && dto.Role != "Manager")
                return BadRequest(new { Message = "Role must be Administrator or Manager for onboarding." });

            // ── Phone uniqueness check ──
            if (!string.IsNullOrWhiteSpace(dto.Phone))
            {
                var phoneInUse = await context.Users.AnyAsync(u => u.PhoneNumber == dto.Phone);
                if (phoneInUse)
                    return BadRequest(new { Message = "This phone number is already registered." });
            }

            // ── Step 1: Verify OTP ──
            var otpRecord = await context.EmailOtps
                .Where(o => o.Email == dto.Email && o.Otp == dto.Otp && !o.IsUsed)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otpRecord == null)
                return BadRequest(new { Message = "Invalid OTP." });

            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());

            if (otpRecord.ExpiresAt < istNow)
                return BadRequest(new { Message = "OTP has expired. Please request a new one." });

            // ── Step 2: Create user ──
            var adminDto = new CreateAdminManagerDto
            {
                FullName = dto.FullName,
                Phone = dto.Phone,
                CountryCode = dto.CountryCode,
                Email = dto.Email,
                Role = dto.Role,
                Password = dto.Password,
                ReferralCode = dto.ReferralCode
            };

            var (succeeded, errors, userId, inviteCode) = await accountService.CreateAdminManagerAsync(adminDto);
            if (!succeeded || string.IsNullOrEmpty(userId))
                return BadRequest(new { Errors = errors });

            // Mark OTP as used only after user creation succeeds
            otpRecord.IsUsed = true;
            await context.SaveChangesAsync();

            // ── Step 3: Create store with branches ──
            var storeName = string.IsNullOrWhiteSpace(dto.StoreName) ? dto.FullName : dto.StoreName;

            var storeDto = new CreateStoreWithBranchesDto
            {
                AdminId = userId,
                Logo = dto.Logo,
                StoreName = storeName,
                BusinessType = dto.BusinessType,
                Phone = string.IsNullOrWhiteSpace(dto.StorePhone) ? dto.Phone : dto.StorePhone,
                Email = string.IsNullOrWhiteSpace(dto.StoreEmail) ? dto.Email : dto.StoreEmail,
                Address = dto.Address,
                State = dto.State,
                GSTIN = dto.GSTIN,
                Country = dto.Country,
                Branches = dto.Branches
            };

            try
            {
                var storeResult = await storeService.CreateWithBranchesAsync(storeDto);

                // Start 7-day free trial for Administrator — one trial per branch
                if (adminDto.Role == "Administrator" && storeResult?.StoreId > 0 && storeResult.Branches?.Count > 0)
                {
                    foreach (var branch in storeResult.Branches)
                    {
                        try
                        {
                            await subscriptionService.StartTrialAsync(userId, storeResult.StoreId, branch.Id);
                        }
                        catch
                        {
                            // Trial creation failure should not block onboarding
                        }
                    }
                }

                return Ok(new
                {
                    Message = "User and store created successfully.",
                    UserId = userId,
                    InviteCode = inviteCode,
                    Store = storeResult
                });
            }
            catch (Exception ex)
            {
                // Compensating action: delete the orphaned user since store creation failed
                try { await accountService.DeleteUserAsync(userId); }
                catch { /* Best effort cleanup */ }

                // Build full inner-exception chain for diagnostics
                var innerMessages = new List<string>();
                var inner = ex.InnerException;
                while (inner != null)
                {
                    innerMessages.Add(inner.Message);
                    inner = inner.InnerException;
                }

                return StatusCode(500, new
                {
                    Message = "Store creation failed. User has been cleaned up. Please try again.",
                    Error = ex.Message,
                    InnerErrors = innerMessages
                });
            }
        }
    }
}