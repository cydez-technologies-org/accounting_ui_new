using BillingManagementSystem.Api.Services;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Middleware
{
    public class DistributorDomainMiddleware(RequestDelegate next, IConfiguration config)
    {
        private readonly string _superAdminDomain =
            config["SuperAdminDomain"] ?? string.Empty;

        public async Task InvokeAsync(
            HttpContext context,
            ITenantService tenantService,
            ApplicationDbContext db,
            StorefrontDomainService storefront)
        {
            var host = context.Request.Host.Host.ToLowerInvariant();

            // Always prefer X-Frontend-Domain header first
            var frontendDomain = context.Request.Headers["X-Frontend-Domain"].FirstOrDefault();
            if (!string.IsNullOrEmpty(frontendDomain))
            {
                host = frontendDomain.ToLowerInvariant();
            }
            else
            {
                // Always check Origin/Referer regardless of host
                var origin = context.Request.Headers["Origin"].FirstOrDefault()
                          ?? context.Request.Headers["Referer"].FirstOrDefault();
                if (!string.IsNullOrEmpty(origin) && Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    host = uri.Host.ToLowerInvariant();
                }
            }

            // 1. SuperAdmin domain check
            if (!string.IsNullOrEmpty(_superAdminDomain) && host == _superAdminDomain)
            {
                tenantService.IsSuperAdminDomain = true;
                tenantService.SetDistributorId(null);
                await next(context);
                return;
            }

            // 2. Domain match from DB
            var distributor = await db.Distributors
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Domain != null && d.Domain.ToLower() == host);

            if (distributor != null)
            {
                tenantService.IsSuperAdminDomain = false;
                tenantService.SetDistributorId(distributor.Id);
                await next(context);
                return;
            }

            // 3. X-Distributor-Id header fallback (mobile apps)
            var distributorHeader = context.Request.Headers["X-Distributor-Id"].FirstOrDefault();
            if (!string.IsNullOrEmpty(distributorHeader) && int.TryParse(distributorHeader, out var distributorIdFromHeader))
            {
                var mobileDistributor = await db.Distributors
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.Id == distributorIdFromHeader);

                if (mobileDistributor != null)
                {
                    tenantService.IsSuperAdminDomain = false;
                    tenantService.SetDistributorId(mobileDistributor.Id);
                    await next(context);
                    return;
                }
            }

            // 4. Storefront (shop website) host: a customer-facing site, not a staff panel.
            //    SuperAdmin login is refused there; other users are not tied to a distributor.
            if (await storefront.IsStorefrontHostAsync(host))
            {
                tenantService.IsSuperAdminDomain = false;
                tenantService.SetDistributorId(null);
                await next(context);
                return;
            }

            // 5. Unknown domain — treat as SuperAdmin
            tenantService.IsSuperAdminDomain = true;
            tenantService.SetDistributorId(null);
            await next(context);
        }
    }
}
