using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Passwordless sign-in for shoppers on the online store website: phone number + WhatsApp code.
    /// The same two calls create the account (first time) or sign in (returning shopper).
    /// The older password flow in <see cref="BuyerController"/> is left as it is (the app uses it).
    /// </summary>
    [ApiController]
    [Route("api/Buyer/otp")]
    public class BuyerOtpController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IJwtTokenService jwtTokenService,
        IWhatsAppSender whatsAppSender,
        ApplicationDbContext context,
        ITenantService tenantService,
        IMemoryCache cache) : ControllerBase
    {
        private const string BuyerRole = "Buyer";
        private const int OtpMinutes = 10;
        private const int ResendSeconds = 30;
        private const int MaxSendsPerHour = 5;
        private const int MaxWrongTries = 5;
        private const int RefreshDays = 30;

        public class RequestOtpDto
        {
            [Required, MaxLength(20)]
            public string MobileNumber { get; set; } = string.Empty;
        }

        public class VerifyOtpDto
        {
            [Required, MaxLength(20)]
            public string MobileNumber { get; set; } = string.Empty;

            [Required, MaxLength(6)]
            public string Otp { get; set; } = string.Empty;

            /// <summary>Needed the first time (new account); ignored for a returning shopper.</summary>
            [MaxLength(200)]
            public string? FullName { get; set; }
        }

        public class RefreshDto
        {
            [Required]
            public string RefreshToken { get; set; } = string.Empty;
        }

        // ────────────────────────────────────────────
        //  POST /api/Buyer/otp/request
        // ────────────────────────────────────────────
        /// <summary>Send a 6-digit code on WhatsApp. Tells the website whether this is a new shopper (ask for a name).</summary>
        [HttpPost("request")]
        public async Task<IActionResult> RequestOtp([FromBody] RequestOtpDto dto)
        {
            var phone = NormalizePhone(dto.MobileNumber);
            if (phone == null)
                return BadRequest(new { Message = "Enter a valid 10-digit mobile number." });

            var (user, isBuyer) = await FindUserAsync(phone);
            if (user != null && !isBuyer)
                return Conflict(new { Message = "This number is used for a shop staff account. Please use another number to shop online." });
            if (user != null && !user.IsActive)
                return BadRequest(new { Message = "This account is deactivated. Please contact the shop." });

            // Throttle: one code per 30 seconds, five per hour, per number.
            var lastKey = $"buyer-otp:last:{phone}";
            var countKey = $"buyer-otp:count:{phone}";
            if (cache.TryGetValue(lastKey, out DateTime last) && (DateTime.UtcNow - last).TotalSeconds < ResendSeconds)
            {
                var wait = ResendSeconds - (int)(DateTime.UtcNow - last).TotalSeconds;
                return StatusCode(429, new { Message = $"Please wait {wait} seconds before asking for a new code.", RetryAfterSeconds = wait });
            }
            var sends = cache.GetOrCreate(countKey, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1); return 0; });
            if (sends >= MaxSendsPerHour)
                return StatusCode(429, new { Message = "Too many codes asked for this number. Please try again in an hour." });

            var otpKey = OtpKey(phone);
            var now = DateTimeHelper.Now(tenantService.GetCountryCode());
            foreach (var old in await context.EmailOtps.Where(o => o.Email == otpKey && !o.IsUsed).ToListAsync())
                old.IsUsed = true;

            var otp = Random.Shared.Next(100000, 1000000).ToString();
            context.EmailOtps.Add(new EmailOtp
            {
                Email = otpKey,
                Phone = phone,
                Otp = otp,
                ExpiresAt = now.AddMinutes(OtpMinutes),
                CreatedAt = now
            });
            await context.SaveChangesAsync();

            // Pass "91…": the shared sender treats a bare number starting with 60, 61, 65, 971, 966, … as foreign.
            var sent = await whatsAppSender.SendOtpAsync("91" + phone, user?.FullName ?? "Customer", otp);
            if (!sent)
                return StatusCode(502, new { Message = "Couldn't send the code on WhatsApp. Please try again." });

            cache.Set(lastKey, DateTime.UtcNow, TimeSpan.FromSeconds(ResendSeconds));
            cache.Set(countKey, sends + 1, TimeSpan.FromHours(1));
            cache.Remove(TriesKey(phone));

            return Ok(new
            {
                Message = "Code sent on WhatsApp.",
                IsNewUser = user == null,
                ExpiresInMinutes = OtpMinutes,
                ResendAfterSeconds = ResendSeconds
            });
        }

        // ────────────────────────────────────────────
        //  POST /api/Buyer/otp/verify
        // ────────────────────────────────────────────
        /// <summary>Check the code; create the shopper's account the first time; return tokens.</summary>
        [HttpPost("verify")]
        public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpDto dto)
        {
            var phone = NormalizePhone(dto.MobileNumber);
            if (phone == null)
                return BadRequest(new { Message = "Enter a valid 10-digit mobile number." });

            var otpKey = OtpKey(phone);
            var now = DateTimeHelper.Now(tenantService.GetCountryCode());
            var record = await context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (record == null || record.ExpiresAt < now)
                return BadRequest(new { Message = "This code has expired. Please ask for a new one." });

            if (record.Otp != dto.Otp.Trim())
            {
                // Five wrong tries and the code stops working.
                var tries = cache.GetOrCreate(TriesKey(phone), e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OtpMinutes); return 0; }) + 1;
                cache.Set(TriesKey(phone), tries, TimeSpan.FromMinutes(OtpMinutes));
                if (tries >= MaxWrongTries)
                {
                    record.IsUsed = true;
                    await context.SaveChangesAsync();
                    return BadRequest(new { Message = "Too many wrong tries. Please ask for a new code." });
                }
                return BadRequest(new { Message = "That code is not right. Please check WhatsApp and try again.", TriesLeft = MaxWrongTries - tries });
            }

            var (user, isBuyer) = await FindUserAsync(phone);
            if (user != null && !isBuyer)
                return Conflict(new { Message = "This number is used for a shop staff account. Please use another number to shop online." });
            if (user != null && !user.IsActive)
                return BadRequest(new { Message = "This account is deactivated. Please contact the shop." });

            var isNew = user == null;
            if (isNew && string.IsNullOrWhiteSpace(dto.FullName))
                return BadRequest(new { Message = "Please enter your name.", NeedsName = true });

            record.IsUsed = true;
            cache.Remove(TriesKey(phone));

            if (isNew)
            {
                if (!await roleManager.RoleExistsAsync(BuyerRole))
                    await roleManager.CreateAsync(new IdentityRole(BuyerRole));

                user = new ApplicationUser
                {
                    UserName = phone,
                    PhoneNumber = phone,
                    PhoneNumberConfirmed = true,
                    FullName = dto.FullName!.Trim(),
                    IsActive = true,
                    CreatedAt = now
                };
                var created = await userManager.CreateAsync(user); // no password: they sign in with a code
                if (!created.Succeeded)
                    return BadRequest(new { Message = "Couldn't create your account.", Errors = created.Errors.Select(e => e.Description) });
                await userManager.AddToRoleAsync(user, BuyerRole);

                // Same as the app's register: link the shop's customer records with this number.
                var customers = await context.Customers
                    .Where(c => c.MobileNumber == phone && c.BuyerUserId == null)
                    .ToListAsync();
                foreach (var c in customers)
                    c.BuyerUserId = user.Id;
            }
            else if (!user!.PhoneNumberConfirmed)
            {
                user.PhoneNumberConfirmed = true;
            }

            return Ok(await IssueTokensAsync(user!, now, isNew));
        }

        // ────────────────────────────────────────────
        //  POST /api/Buyer/otp/refresh
        // ────────────────────────────────────────────
        /// <summary>New tokens for a signed-in shopper (the refresh token is swapped for a new one).</summary>
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshDto dto)
        {
            var now = DateTimeHelper.Now(tenantService.GetCountryCode());
            var stored = await context.RefreshTokens
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Token == dto.RefreshToken && !r.IsRevoked);

            if (stored?.User == null || stored.ExpiresAt < now || !stored.User.IsActive)
                return Unauthorized(new { Message = "Please sign in again." });

            var roles = await userManager.GetRolesAsync(stored.User);
            if (!roles.Contains(BuyerRole))
                return Unauthorized(new { Message = "Please sign in again." });

            stored.IsRevoked = true;
            stored.RevokedAt = now;
            return Ok(await IssueTokensAsync(stored.User, now, false));
        }

        private async Task<object> IssueTokensAsync(ApplicationUser user, DateTime now, bool isNew)
        {
            var accessToken = jwtTokenService.GenerateAccessToken(user, new List<string> { BuyerRole }, null, null, null);
            var refreshToken = jwtTokenService.GenerateRefreshToken();
            context.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                Token = refreshToken,
                ExpiresAt = now.AddDays(RefreshDays),
                CreatedAt = now,
                DeviceName = "Online store",
                Platform = "Web",
                LastActiveAt = now
            });
            await context.SaveChangesAsync();

            return new
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                FullName = user.FullName,
                MobileNumber = user.PhoneNumber,
                IsNewUser = isNew
            };
        }

        /// <summary>The account with this number, and whether it is a shopper (Buyer) account.</summary>
        private async Task<(ApplicationUser? User, bool IsBuyer)> FindUserAsync(string phone)
        {
            var users = await context.Users
                .Where(u => u.PhoneNumber == phone || u.PhoneNumber == "+91" + phone || u.PhoneNumber == "91" + phone)
                .ToListAsync();
            foreach (var u in users)
                if (await userManager.IsInRoleAsync(u, BuyerRole))
                    return (u, true);
            return (users.FirstOrDefault(), false);
        }

        /// <summary>10-digit Indian mobile number, or null. Accepts spaces, dashes, +91, 91 or a leading 0.</summary>
        private static string? NormalizePhone(string? raw)
        {
            var digits = new string((raw ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length == 12 && digits.StartsWith("91")) digits = digits[2..];
            else if (digits.Length == 11 && digits.StartsWith('0')) digits = digits[1..];
            return digits.Length == 10 && "6789".Contains(digits[0]) ? digits : null;
        }

        // Same key format as the app's /api/Buyer/send-otp, so one table holds both.
        private static string OtpKey(string phone) => phone + "@buyer.otp";
        private static string TriesKey(string phone) => $"buyer-otp:tries:{phone}";
    }
}
