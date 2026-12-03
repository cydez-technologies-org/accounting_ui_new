using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Middleware
{
    public class TenantMiddleware
    {
        private readonly RequestDelegate _next;

        public TenantMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, ITenantService tenantService, UserManager<ApplicationUser> userManager, ApplicationDbContext dbContext)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                // Check if user is SuperAdmin - they bypass all tenant restrictions
                var roleClaim = context.User.FindFirst(ClaimTypes.Role)?.Value;
                if (roleClaim == "SuperAdmin")
                {
                    // SuperAdmin has unrestricted access, no tenant context needed
                    await _next(context);
                    return;
                }

                // Extract StoreId from JWT claims
                var storeIdClaim = context.User.FindFirst("StoreId")?.Value;
                if (!string.IsNullOrEmpty(storeIdClaim) && int.TryParse(storeIdClaim, out var storeId))
                {
                    tenantService.SetStoreId(storeId);

                    // Resolve store's country code for timezone-aware timestamps
                    var countryCode = await dbContext.Stores
                        .Where(s => s.Id == storeId)
                        .Select(s => s.Country)
                        .FirstOrDefaultAsync();
                    tenantService.SetCountryCode(countryCode ?? "IN");
                }

                // Extract BranchId from JWT claims
                var branchIdClaim = context.User.FindFirst("BranchId")?.Value;
                if (!string.IsNullOrEmpty(branchIdClaim) && int.TryParse(branchIdClaim, out var branchId))
                {
                    tenantService.SetBranchId(branchId);
                }

                // Extract UserId from JWT claims
                var userIdClaim = context.User.FindFirst("UserId")?.Value 
                                  ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userIdClaim))
                {
                    tenantService.SetUserId(userIdClaim);

                    // Enforce active-status check: reject deactivated users immediately
                    var user = await userManager.FindByIdAsync(userIdClaim);
                    if (user != null && !user.IsActive)
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.ContentType = "application/json";
                        await context.Response.WriteAsync("{\"error\":\"Unauthorized\",\"message\":\"Your account has been deactivated. Please contact your administrator.\",\"statusCode\":401}");
                        return;
                    }
                }
            }

            await _next(context);
        }
    }
}
