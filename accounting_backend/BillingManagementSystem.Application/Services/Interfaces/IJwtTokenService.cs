using BillingManagementSystem.Domain.Models;
using System.Security.Claims;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IJwtTokenService
    {
        string GenerateAccessToken(ApplicationUser user, IList<string> roles, int? storeId, int? branchId, int? dealerId, int? distributorId = null, string? deviceId = null);
        string GenerateRefreshToken();
        ClaimsPrincipal? ValidateToken(string token);
    }
}
