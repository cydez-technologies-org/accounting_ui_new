using BillingManagementSystem.Application.Dtos.Account;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AccountController(
        IAccountService accountService,
        IActivityLogService activityLogService,
        IWhatsAppSender whatsAppSender,
        ApplicationDbContext context,
        ITenantService tenantService) : ControllerBase
    {
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, errors) = await accountService.RegisterAsync(dto);
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = $"{dto.Role} user registered successfully" });
        }

        [HttpPost("create-admin-manager")]
        public async Task<IActionResult> CreateAdminManager(CreateAdminManagerDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Only allow Administrator or Manager roles
            if (dto.Role != "Administrator" && dto.Role != "Manager")
            {
                return BadRequest(new { Message = "This endpoint only creates Administrator or Manager users. Use /register for Staff." });
            }

            var (succeeded, errors, userId, inviteCode) = await accountService.CreateAdminManagerAsync(dto);
            if (!succeeded)
            {
                if (errors.Any(e => e == "EMAIL_EXISTS"))
                {
                    return Conflict(new { Message = $"An account with email '{dto.Email}' already exists. Please use a different email or login with existing credentials." });
                }
                if (errors.Any(e => e == "EMAIL_SEND_FAILED"))
                {
                    return Ok(new { Message = $"{dto.Role} user created successfully, but email could not be sent. Please use forgot password to set credentials.", AdminId = userId, InviteCode = inviteCode });
                }
                return BadRequest(new { Errors = errors });
            }

            return Ok(new { Message = $"{dto.Role} user created successfully. Please check your email for login credentials.", AdminId = userId, InviteCode = inviteCode });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var response = await accountService.LoginAsync(dto);
            if (response == null)
                return Unauthorized(new { Message = "Invalid credentials" });

            // Log successful login
            try
            {
                await activityLogService.LogAsync(response.UserId, response.StoreId, response.BranchId,
                    "Login", $"User logged in successfully");
            }
            catch { }

            return Ok(response);
        }

        [Authorize]
        [HttpGet("StoreOwner-invite-code")]
        public async Task<IActionResult> GetStoreOwnerInviteCode()
        {
            var result = await accountService.GetCustomerInviteCodeAsync();
            if (result == null)
                return NotFound(new { Message = "User not found" });

            return Ok(result);
        }

        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken(RefreshTokenRequestDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var response = await accountService.RefreshTokenAsync(dto);
            if (response == null)
                return Unauthorized(new { Message = "Invalid or expired refresh token" });

            return Ok(response);
        }

        [Authorize]
        [HttpPost("revoke-token")]
        public async Task<IActionResult> RevokeToken()
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            await accountService.RevokeTokenAsync(userId);
            return Ok(new { Message = "All tokens revoked successfully" });
        }

        [Authorize]
        [HttpGet("active-devices")]
        public async Task<IActionResult> GetActiveDevices()
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await accountService.GetActiveDevicesAsync(userId);
            return Ok(result);
        }

        [Authorize]
        [HttpPost("revoke-device/{id:int}")]
        public async Task<IActionResult> RevokeDevice(int id)
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var revoked = await accountService.RevokeDeviceAsync(userId, id);
            if (!revoked)
                return NotFound(new { Message = "Device session not found or already logged out" });

            return Ok(new { Message = "Device logged out successfully" });
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            try { await activityLogService.LogAsync("Logout", "User logged out"); }
            catch { }
            await accountService.LogoutAsync();
            return Ok(new { Message = "Logged out" });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var maskedEmail = await accountService.GeneratePasswordResetTokenAsync(dto);

            if (maskedEmail == null)
                return BadRequest(new { Message = "Failed to send OTP. Please verify your phone number." });

            return Ok(new { Message = $"OTP sent to {maskedEmail}", Email = maskedEmail });
        }

        [HttpPost("verify-reset-otp")]
        public async Task<IActionResult> VerifyResetOtp(VerifyResetOtpDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, token, email) = await accountService.VerifyResetOtpAsync(dto);

            if (!succeeded)
                return BadRequest(new { Message = "Invalid or expired OTP" });

            return Ok(new { Message = "OTP verified", Token = token, Email = email });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, errors) = await accountService.ResetPasswordAsync(dto);
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = "Password reset successfully" });
        }

        [HttpPost("init-roles")]
        public async Task<IActionResult> InitRoles()
        {
            await accountService.EnsureRolesAsync();
            return Ok(new { Message = "Roles initialized" });
        }

        [HttpPost("init-superadmin")]
        public async Task<IActionResult> InitSuperAdmin()
        {
            var (succeeded, message) = await accountService.InitializeSuperAdminAsync();
            
            if (!succeeded)
                return BadRequest(new { Message = message });

            return Ok(new { 
                Message = message,
                Email = "admin@cydeztechnologies.com",
                Password = "CydezSuper@2026",
                Company = "Cydez Technologies",
                Role = "SuperAdmin"
            });
        }

        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpPost("change-role")]
        public async Task<IActionResult> ChangeRole(ChangeRoleDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var ok = await accountService.ChangeUserRoleAsync(dto.Email, dto.Role);
            if (!ok) return BadRequest(new { Message = "Failed to change role. Ensure email exists and role is one of Administrator/Manager/Staff." });

            return Ok(new { Message = "Role changed successfully" });
        }

        /// <summary>
        /// Get all users for the current store (tenant-specific)
        /// Admins see all users, Managers/Staff see only their branch users
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
        [HttpGet("users")]
        public async Task<IActionResult> GetUsers([FromQuery] string? role = null)
        {
            var users = await accountService.GetUsersAsync(role);
            return Ok(users);
        }

        /// <summary>
        /// Get the distinct roles for the current store, optionally filtered by branch.
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
        [HttpGet("roles")]
        public async Task<IActionResult> GetRoles([FromQuery] int? branchId = null)
        {
            var roles = await accountService.GetRolesAsync(branchId);
            return Ok(roles);
        }

        [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
        [HttpGet("staff")]
        public async Task<IActionResult> GetStaffByBranch([FromQuery] int? branchId)
        {
            var storeId = context.StoreUsers
                .Where(su => su.UserId == User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value)
                .Select(su => su.StoreId)
                .FirstOrDefault();

            var effectiveBranchId = branchId ?? (int.TryParse(User.FindFirst("BranchId")?.Value, out var b) ? b : (int?)null);

            var query = context.StoreUsers
                .Include(su => su.User)
                .Where(su => su.StoreId == storeId);

            if (effectiveBranchId.HasValue)
                query = query.Where(su => su.BranchId == effectiveBranchId.Value);

            var storeUsers = await query.ToListAsync();

            var userManager = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<BillingManagementSystem.Domain.Models.ApplicationUser>>();
            var result = new List<object>();

            foreach (var su in storeUsers)
            {
                if (su.User == null || !su.User.IsActive) continue;
                var roles = await userManager.GetRolesAsync(su.User);
                if (roles.Contains("Salesman"))
                {
                    result.Add(new
                    {
                        id = su.UserId,
                        fullName = su.User.FullName ?? "",
                        phone = su.User.PhoneNumber,
                        role = roles.FirstOrDefault() ?? "Staff",
                        branchId = su.BranchId
                    });
                }
            }

            return Ok(result);
        }

        /// <summary>
        /// Get a specific user by ID (tenant-specific)
        /// Admins can view any user, Managers/Staff can only view users in their branch
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
        [HttpGet("users/{userId}")]
        public async Task<IActionResult> GetUserById(string userId)
        {
            var user = await accountService.GetUserByIdAsync(userId);
            if (user == null)
                return NotFound(new { Message = "User not found or does not belong to your store" });

            return Ok(user);
        }

        /// <summary>
        /// Partially update a user (tenant-specific). Admins only.
        /// Only the fields present in the body are changed (fullName, email, phone,
        /// countryCode, incentivePercentage, isActive).
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpPatch("users/{userId}")]
        public async Task<IActionResult> UpdateUser(string userId, [FromBody] UpdateUserDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, notFound, errors) = await accountService.UpdateUserAsync(userId, dto);
            if (notFound)
                return NotFound(new { Message = errors.FirstOrDefault() ?? "User not found" });
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = "User updated successfully" });
        }

        /// <summary>
        /// Delete a user (tenant-specific - can only delete users in same store)
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpDelete("users/{userId}")]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            var success = await accountService.DeleteUserAsync(userId);
            if (!success)
                return NotFound(new { Message = "User not found or does not belong to your store" });

            return Ok(new { Message = "User deleted successfully" });
        }

        /// <summary>
        /// Get the current logged-in user's profile
        /// </summary>
        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> GetCurrentUserProfile()
        {
            var profile = await accountService.GetCurrentUserProfileAsync();
            if (profile == null)
                return NotFound(new { Message = "User profile not found" });

            return Ok(profile);
        }

        /// <summary>
        /// Update the current logged-in user's profile (name, phone)
        /// </summary>
        [Authorize]
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile(UpdateProfileDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, errors) = await accountService.UpdateProfileAsync(dto);
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = "Profile updated successfully" });
        }

        /// <summary>
        /// Change the current logged-in user's password
        /// </summary>
        [Authorize]
        [HttpPut("change-password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var (succeeded, errors) = await accountService.ChangePasswordAsync(dto);
            if (!succeeded)
                return BadRequest(new { Errors = errors });

            return Ok(new { Message = "Password changed successfully" });
        }

        [HttpPost("iosLoginCheck")]
        public async Task<IActionResult> IosLoginCheck(IosLoginCheckDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var exists = await accountService.CheckMobileNumberExistsAsync(dto.Number);

            if (exists)
                return Ok(new { success = true, message = "Please Enter Password" });

            // Number not registered — generate and send OTP via WhatsApp
            var oldOtps = await context.EmailOtps
                .Where(o => o.Email == dto.Number + "@phone.otp" && !o.IsUsed)
                .ToListAsync();
            foreach (var old in oldOtps)
                old.IsUsed = true;

            var otp = Random.Shared.Next(100000, 999999).ToString();
            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());

            context.EmailOtps.Add(new EmailOtp
            {
                Email = dto.Number + "@phone.otp",
                Otp = otp,
                ExpiresAt = istNow.AddMinutes(10),
                CreatedAt = istNow
            });
            await context.SaveChangesAsync();

            var sent = await whatsAppSender.SendOtpAsync(dto.Number, "User", otp);
            if (!sent)
                return StatusCode(500, new { success = false, message = "Failed to send OTP. Please try again." });

            return Ok(new { success = false, message = "Otp Sended Successfully" });
        }

        [HttpPost("iosLoginOtpVerify")]
        public async Task<IActionResult> IosLoginOtpVerify(IosLoginOtpVerifyDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var istNow = DateTimeHelper.Now(tenantService.GetCountryCode());
            var key = dto.Number + "@phone.otp";

            var otpRecord = await context.EmailOtps
                .Where(o => o.Email == key && o.Otp == dto.Otp && !o.IsUsed)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otpRecord == null)
                return Ok(new { success = false, message = "The OTP you entered is incorrect. Please try again." });

            if (otpRecord.ExpiresAt < istNow)
                return Ok(new { success = false, message = "Your OTP has expired. Please request a new one." });

            otpRecord.IsUsed = true;
            await context.SaveChangesAsync();

            return Ok(new { success = true, message = "OTP verified successfully." });
        }

        [HttpGet("iosVerifyNumbers")]
        public async Task<IActionResult> IosVerifyNumbers()
        {
            var verifiedNumbers = await context.EmailOtps
                .Where(o => o.Email.EndsWith("@phone.otp") && o.IsUsed)
                .Select(o => o.Email.Replace("@phone.otp", ""))
                .Distinct()
                .Select(number => new
                {
                    fullName = "User",
                    number
                })
                .ToListAsync();

            return Ok(verifiedNumbers);
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("store-delete/request-otp")]
        public async Task<IActionResult> RequestStoreDeleteOtp()
        {
            var (succeeded, message) = await accountService.RequestStoreDeleteOtpAsync();
            if (!succeeded)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("store-delete/confirm")]
        public async Task<IActionResult> ConfirmStoreDelete(ConfirmStoreDeleteDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var (succeeded, message) = await accountService.ConfirmStoreDeleteAsync(dto.Otp);
                if (!succeeded)
                    return BadRequest(new { Message = message });

                return Ok(new { Message = message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { Message = "An error occurred while deleting the account. Please try again." });
            }
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("DeleteUserPermanent")]
        public async Task<IActionResult> DeleteUserPermanent([FromBody] string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest(new { Message = "UserId is required." });

            var user = await context.Users.FindAsync(userId);
            if (user == null)
                return NotFound(new { Message = "User not found." });

            // Dynamically finds and clears ALL FK references to AspNetUsers, so future tables are handled automatically
            var sql = @"
                DECLARE @UserId NVARCHAR(450) = @p0;
                DECLARE @disableSql NVARCHAR(MAX) = '';
                DECLARE @deleteSql NVARCHAR(MAX) = '';
                DECLARE @enableSql NVARCHAR(MAX) = '';

                -- Collect ALL tables that have any FK constraint (not just to AspNetUsers)
                -- We disable their constraints so child-of-child deletes don't block
                SELECT @disableSql = @disableSql +
                    'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(parent_object_id)) +
                    ' NOCHECK CONSTRAINT ' + QUOTENAME(name) + '; '
                FROM sys.foreign_keys;

                SELECT @enableSql = @enableSql +
                    'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(parent_object_id)) +
                    ' WITH CHECK CHECK CONSTRAINT ' + QUOTENAME(name) + '; '
                FROM sys.foreign_keys;

                -- Build DELETE/SET NULL for every FK pointing to AspNetUsers
                SELECT @deleteSql = @deleteSql +
                    CASE
                        WHEN c.is_nullable = 1 THEN
                            'UPDATE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) +
                            ' SET ' + QUOTENAME(c.name) + ' = NULL WHERE ' + QUOTENAME(c.name) + ' = @UserId; '
                        ELSE
                            'DELETE FROM ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + '.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) +
                            ' WHERE ' + QUOTENAME(c.name) + ' = @UserId; '
                    END
                FROM sys.foreign_key_columns fkc
                INNER JOIN sys.foreign_keys fk ON fkc.constraint_object_id = fk.object_id
                INNER JOIN sys.columns c ON c.object_id = fkc.parent_object_id AND c.column_id = fkc.parent_column_id
                WHERE fkc.referenced_object_id = OBJECT_ID('dbo.AspNetUsers')
                  AND OBJECT_NAME(fk.parent_object_id) <> 'AspNetUsers';

                -- Disable all FK constraints
                EXEC sp_executesql @disableSql;

                -- Delete/nullify all references to this user
                SET @deleteSql = @deleteSql + 'DELETE FROM [dbo].[AspNetUsers] WHERE [Id] = @UserId;';
                EXEC sp_executesql @deleteSql, N'@UserId NVARCHAR(450)', @UserId;

                -- Re-enable all FK constraints
                EXEC sp_executesql @enableSql;
            ";

            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                await context.Database.ExecuteSqlRawAsync(sql, userId);
                await transaction.CommitAsync();
                return Ok(new { Message = "User and all related data permanently deleted." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { Message = "Failed to delete user.", Error = ex.Message });
            }
        }
    }
}
