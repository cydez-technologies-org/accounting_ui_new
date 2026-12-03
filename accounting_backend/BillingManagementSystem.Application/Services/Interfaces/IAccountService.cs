using BillingManagementSystem.Application.Dtos.Account;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IAccountService
    {
        Task<(bool Succeeded, IEnumerable<string> Errors)> RegisterAsync(RegisterDto dto);
        Task<(bool Succeeded, IEnumerable<string> Errors, string? UserId, string? CustomerCode, string? InviteCode)> CreateUserAsync(CreateUserDto dto, bool generateCustomerCode = false);
        Task<(bool Succeeded, IEnumerable<string> Errors, string? UserId, string? InviteCode)> CreateAdminManagerAsync(CreateAdminManagerDto dto);
        Task<LoginResponseDto?> LoginAsync(LoginDto dto);
        Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenRequestDto dto);
        Task<bool> RevokeTokenAsync(string userId);
        Task<ActiveDevicesResponseDto> GetActiveDevicesAsync(string userId);
        Task<bool> RevokeDeviceAsync(string userId, int tokenId);
        Task LogoutAsync();
        Task<(bool Succeeded, IEnumerable<string> Errors)> ResetPasswordAsync(ResetPasswordDto dto);
        Task EnsureRolesAsync();
        Task<(bool Succeeded, string Message)> InitializeSuperAdminAsync();
        Task<bool> ChangeUserRoleAsync(string email, string role);
        Task<string?> GeneratePasswordResetTokenAsync(ForgotPasswordDto dto); // Returns masked email on success, null on failure
        Task<(bool Succeeded, string? Token, string? Email)> VerifyResetOtpAsync(VerifyResetOtpDto dto);
        Task<IEnumerable<UserDto>> GetUsersAsync(string? role = null);
        Task<IEnumerable<string>> GetRolesAsync(int? branchId = null);
        Task<UserDto?> GetUserByIdAsync(string userId);
        Task<(bool Succeeded, bool NotFound, IEnumerable<string> Errors)> UpdateUserAsync(string userId, UpdateUserDto dto);
        Task<bool> DeleteUserAsync(string userId);
        
        // Profile methods
        Task<UserDto?> GetCurrentUserProfileAsync();
        Task<(bool Succeeded, IEnumerable<string> Errors)> UpdateProfileAsync(UpdateProfileDto dto);
        Task<(bool Succeeded, IEnumerable<string> Errors)> ChangePasswordAsync(ChangePasswordDto dto);

        // Invite code
        Task<CustomerInviteCodeDto?> GetCustomerInviteCodeAsync();

        // Check if email exists
        Task<object?> FindByEmailAsync(string email);

        // Toggle waiter active/inactive
        Task<(bool Succeeded, string Message, bool IsActive)> ToggleUserStatusAsync(string userId);

        // iOS login check - verify mobile number exists
        Task<bool> CheckMobileNumberExistsAsync(string number);

        // Store account deletion
        Task<(bool Succeeded, string Message)> RequestStoreDeleteOtpAsync();
        Task<(bool Succeeded, string Message)> ConfirmStoreDeleteAsync(string otp);
    }
}
