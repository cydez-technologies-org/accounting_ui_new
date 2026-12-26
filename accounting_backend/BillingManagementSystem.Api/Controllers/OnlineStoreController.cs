using BillingManagementSystem.Api.Services;
using BillingManagementSystem.Application.Dtos.OnlineStore;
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
    [Authorize(Roles = "SuperAdmin,Administrator,Manager")]
    public class OnlineStoreController(ApplicationDbContext context, IWebHostEnvironment env, ITenantService tenantService, StorefrontDomainService storefront) : ControllerBase
    {
        private int? GetStoreId() =>
            int.TryParse(User.FindFirst("StoreId")?.Value, out var id) ? id : null;

        private int? GetBranchId() =>
            int.TryParse(User.FindFirst("BranchId")?.Value, out var id) ? id : null;

        // ════════════════════════════════════════════
        //  ONLINE STORE SETTINGS
        // ════════════════════════════════════════════

        /// <summary>
        /// Get online store settings for a branch
        /// </summary>
        [HttpGet("settings/{branchId}")]
        public async Task<IActionResult> GetSettings(int branchId)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var settings = await context.OnlineStoreSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);

            if (settings == null)
                return Ok(new OnlineStoreSettingsDto
                {
                    StoreId = storeId.Value,
                    BranchId = branchId,
                    IsOnlineStoreEnabled = false,
                    MinimumOrderAmount = 0,
                    AcceptCOD = true,
                    AcceptOnlinePayment =  false,
                    EstimatedDeliveryMinutes = 30,
                    AutoAcceptOrders = false,
                    AllowStorePickup = false
                });

            return Ok(new OnlineStoreSettingsDto
            {
                Id = settings.Id,
                StoreId = settings.StoreId,
                BranchId = settings.BranchId,
                IsOnlineStoreEnabled = settings.IsOnlineStoreEnabled,
                MinimumOrderAmount = settings.MinimumOrderAmount,
                AcceptCOD = settings.AcceptCOD,
                AcceptOnlinePayment = settings.AcceptOnlinePayment,
                StoreOpenTime = settings.StoreOpenTime,
                StoreCloseTime = settings.StoreCloseTime,
                EstimatedDeliveryMinutes = settings.EstimatedDeliveryMinutes,
                AutoAcceptOrders = settings.AutoAcceptOrders,
                AllowStorePickup = settings.AllowStorePickup,
                PickupReadyMinutes = settings.PickupReadyMinutes,
                StoreDescription = settings.StoreDescription,
                BannerImageUrl = settings.BannerImageUrl,
                ContactPhoneNumber = settings.ContactPhoneNumber
            });
        }

        /// <summary>
        /// Create or update online store settings for a branch
        /// </summary>
        [HttpPut("settings/{branchId}")]
        public async Task<IActionResult> UpdateSettings(int branchId, [FromBody] UpdateOnlineStoreSettingsDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var settings = await context.OnlineStoreSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);

            if (settings == null)
            {
                settings = new OnlineStoreSettings
                {
                    StoreId = storeId.Value,
                    BranchId = branchId,
                    IsOnlineStoreEnabled = dto.IsOnlineStoreEnabled,
                    MinimumOrderAmount = dto.MinimumOrderAmount,
                    AcceptCOD = dto.AcceptCOD,
                    AcceptOnlinePayment = dto.AcceptOnlinePayment,
                    StoreOpenTime = dto.StoreOpenTime,
                    StoreCloseTime = dto.StoreCloseTime,
                    EstimatedDeliveryMinutes = dto.EstimatedDeliveryMinutes,
                    AutoAcceptOrders = dto.AutoAcceptOrders,
                    AllowStorePickup = dto.AllowStorePickup ?? false,
                    PickupReadyMinutes = dto.PickupReadyMinutes,
                    StoreDescription = dto.StoreDescription,
                    ContactPhoneNumber = dto.ContactPhoneNumber,
                    CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                context.OnlineStoreSettings.Add(settings);
            }
            else
            {
                settings.IsOnlineStoreEnabled = dto.IsOnlineStoreEnabled;
                settings.MinimumOrderAmount = dto.MinimumOrderAmount;
                settings.AcceptCOD = dto.AcceptCOD;
                settings.AcceptOnlinePayment = dto.AcceptOnlinePayment;
                settings.StoreOpenTime = dto.StoreOpenTime;
                settings.StoreCloseTime = dto.StoreCloseTime;
                settings.EstimatedDeliveryMinutes = dto.EstimatedDeliveryMinutes;
                settings.AutoAcceptOrders = dto.AutoAcceptOrders;
                // Older app versions don't send the pickup fields: keep the saved values.
                if (dto.AllowStorePickup.HasValue) settings.AllowStorePickup = dto.AllowStorePickup.Value;
                if (dto.PickupReadyMinutes.HasValue) settings.PickupReadyMinutes = dto.PickupReadyMinutes;
                settings.StoreDescription = dto.StoreDescription;
                settings.ContactPhoneNumber = dto.ContactPhoneNumber;
                settings.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            }

            await context.SaveChangesAsync();
            await storefront.InvalidateStoreAsync(storeId.Value);
            return Ok(new { Message = "Online store settings updated successfully." });
        }

        /// <summary>
        /// Upload or replace banner image for a branch
        /// </summary>
        [HttpPost("settings/{branchId}/banner")]
        public async Task<IActionResult> UploadBanner(int branchId, [FromForm] IFormFile banner)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            if (banner == null || banner.Length == 0)
                return BadRequest(new { Message = "No file uploaded." });

            var settings = await context.OnlineStoreSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);

            if (settings == null)
                return NotFound(new { Message = "Online store settings not found. Create settings first." });

            // Delete old banner file if it exists and is a file path
            if (!string.IsNullOrEmpty(settings.BannerImageUrl) && !settings.BannerImageUrl.StartsWith("data:"))
            {
                var oldPath = Path.Combine(env.WebRootPath, settings.BannerImageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(oldPath))
                    System.IO.File.Delete(oldPath);
            }

            // Save new banner
            var uploadsFolder = Path.Combine(env.WebRootPath, "uploads", "banners");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            var ext = Path.GetExtension(banner.FileName);
            var uniqueName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsFolder, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await banner.CopyToAsync(stream);
            }

            settings.BannerImageUrl = $"/uploads/banners/{uniqueName}";
            settings.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            await context.SaveChangesAsync();
            await storefront.InvalidateStoreAsync(storeId.Value);

            return Ok(new { Message = "Banner uploaded successfully.", bannerImageUrl = settings.BannerImageUrl });
        }

        // ════════════════════════════════════════════
        //  DELIVERY AREAS MAP VIEW
        // ════════════════════════════════════════════

        /// <summary>
        /// Get all delivery areas with branch info for map display
        /// </summary>
        [HttpGet("delivery-areas-map/{branchId}")]
        public async Task<IActionResult> GetDeliveryAreasForMap(int branchId)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var branch = await context.Branches
                .Where(b => b.Id == branchId && b.StoreId == storeId)
                .Select(b => new
                {
                    b.Id,
                    b.BranchName,
                    b.Address,
                    b.City,
                    b.State,
                    b.Pincode
                })
                .FirstOrDefaultAsync();

            if (branch == null)
                return NotFound(new { Message = "Branch not found." });

            var areas = (await context.DeliveryAreas
                .Where(a => a.StoreId == storeId && a.BranchId == branchId)
                .ToListAsync())
                .Select(DeliveryRules.ToDto)
                .ToList();

            return Ok(new
            {
                Branch = branch,
                DeliveryAreas = areas,
                TotalAreas = areas.Count,
                ActiveAreas = areas.Count(a => a.IsActive),
                AreasWithGps = areas.Count(a => a.Latitude != null && a.Longitude != null)
            });
        }

        // ════════════════════════════════════════════
        //  DELIVERY AREAS
        // ════════════════════════════════════════════

        /// <summary>
        /// Get all delivery areas for a branch
        /// </summary>
        [HttpGet("delivery-areas/{branchId}")]
        public async Task<IActionResult> GetDeliveryAreas(int branchId)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var areas = (await context.DeliveryAreas
                .Where(a => a.StoreId == storeId && a.BranchId == branchId)
                .ToListAsync())
                .Select(DeliveryRules.ToDto)
                .ToList();

            return Ok(areas);
        }

        /// <summary>
        /// Add a delivery area to a branch
        /// </summary>
        [HttpPost("delivery-areas/{branchId}")]
        public async Task<IActionResult> CreateDeliveryArea(int branchId, [FromBody] CreateDeliveryAreaDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            if (!await context.Branches.AnyAsync(b => b.Id == branchId && b.StoreId == storeId))
                return NotFound(new { Message = "Branch not found." });

            var (ruleError, rule) = DeliveryRules.Normalize(
                dto.CoverageType, dto.States, dto.DeliveryMethod,
                dto.DeliveryTimeMin, dto.DeliveryTimeMax, dto.DeliveryTimeUnit,
                dto.EstimatedDeliveryMinutes, dto.DeliveryTypes);
            if (ruleError != null)
                return BadRequest(new { Message = ruleError });

            var area = new DeliveryArea
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                CustomerAreaId = dto.CustomerAreaId,
                AreaName = dto.AreaName,
                DeliveryCharge = dto.DeliveryCharge,
                HandlingFee = dto.HandlingFee,
                MinimumOrderAmount = dto.MinimumOrderAmount,
                IsActive = dto.IsActive,
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                RadiusKm = dto.RadiusKm,
                CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
            };
            ApplyRule(area, rule!);

            context.DeliveryAreas.Add(area);
            await context.SaveChangesAsync();

            return Ok(DeliveryRules.ToDto(area));
        }

        /// <summary>
        /// Update a delivery area
        /// </summary>
        [HttpPut("delivery-areas/{id}")]
        public async Task<IActionResult> UpdateDeliveryArea(int id, [FromBody] UpdateDeliveryAreaDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var area = await context.DeliveryAreas
                .FirstOrDefaultAsync(a => a.Id == id && a.StoreId == storeId);

            if (area == null)
                return NotFound(new { Message = "Delivery area not found." });

            var (ruleError, rule) = DeliveryRules.Normalize(
                dto.CoverageType, dto.States, dto.DeliveryMethod,
                dto.DeliveryTimeMin, dto.DeliveryTimeMax, dto.DeliveryTimeUnit,
                dto.EstimatedDeliveryMinutes, dto.DeliveryTypes, existing: area);
            if (ruleError != null)
                return BadRequest(new { Message = ruleError });

            area.AreaName = dto.AreaName;
            area.DeliveryCharge = dto.DeliveryCharge;
            area.HandlingFee = dto.HandlingFee;
            area.MinimumOrderAmount = dto.MinimumOrderAmount;
            area.IsActive = dto.IsActive;
            area.Latitude = dto.Latitude;
            area.Longitude = dto.Longitude;
            area.RadiusKm = dto.RadiusKm;
            ApplyRule(area, rule!);

            await context.SaveChangesAsync();
            return Ok(new { Message = "Delivery area updated successfully.", Area = DeliveryRules.ToDto(area) });
        }

        private static void ApplyRule(DeliveryArea area, DeliveryRules.Normalized rule)
        {
            area.CoverageType = rule.CoverageType;
            area.States = rule.States;
            area.DeliveryMethod = rule.DeliveryMethod;
            area.DeliveryTimeMin = rule.DeliveryTimeMin;
            area.DeliveryTimeMax = rule.DeliveryTimeMax;
            area.DeliveryTimeUnit = rule.DeliveryTimeUnit;
            area.EstimatedDeliveryMinutes = rule.EstimatedDeliveryMinutes;
            area.DeliveryTypes = rule.DeliveryTypes;
        }

        /// <summary>
        /// Delete a delivery area
        /// </summary>
        [HttpDelete("delivery-areas/{id}")]
        public async Task<IActionResult> DeleteDeliveryArea(int id)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var area = await context.DeliveryAreas
                .FirstOrDefaultAsync(a => a.Id == id && a.StoreId == storeId);

            if (area == null)
                return NotFound(new { Message = "Delivery area not found." });

            context.DeliveryAreas.Remove(area);
            await context.SaveChangesAsync();
            return Ok(new { Message = "Delivery area deleted successfully." });
        }

        // ════════════════════════════════════════════
        //  WEBSITE ADDRESSES (storefront subdomains)
        // ════════════════════════════════════════════

        /// <summary>
        /// The store's website address (branch picker) and each branch's address,
        /// with a suggested subdomain where none is set yet.
        /// </summary>
        [HttpGet("website-address")]
        public async Task<IActionResult> GetWebsiteAddresses()
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var addresses = await storefront.GetAddressesAsync(storeId.Value);
            return addresses == null ? NotFound(new { Message = "Store not found." }) : Ok(addresses);
        }

        /// <summary>
        /// Check whether a subdomain can be used. Pass branchId to check for a branch; omit it for the store address.
        /// </summary>
        [HttpGet("website-address/check")]
        public async Task<IActionResult> CheckWebsiteAddress([FromQuery] string subdomain, [FromQuery] int? branchId = null)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });
            if (branchId != null && !await BranchBelongsToStore(branchId.Value, storeId.Value))
                return NotFound(new { Message = "Branch not found." });

            return Ok(await storefront.CheckAvailabilityAsync(subdomain, storeId.Value, branchId));
        }

        /// <summary>Set or change the store's address, e.g. "kumarbakery" → kumarbakery.interface360.in.</summary>
        [HttpPut("website-address/store")]
        public Task<IActionResult> SetStoreWebsiteAddress([FromBody] SetStorefrontSubdomainDto dto) =>
            SetWebsiteAddress(null, dto);

        /// <summary>Set or change a branch's address, e.g. "kumarbakery-thrissur" → kumarbakery-thrissur.interface360.in.</summary>
        [HttpPut("website-address/branch/{branchId}")]
        public Task<IActionResult> SetBranchWebsiteAddress(int branchId, [FromBody] SetStorefrontSubdomainDto dto) =>
            SetWebsiteAddress(branchId, dto);

        /// <summary>Remove the store's address.</summary>
        [HttpDelete("website-address/store")]
        public Task<IActionResult> RemoveStoreWebsiteAddress() => RemoveWebsiteAddress(null);

        /// <summary>Remove a branch's address.</summary>
        [HttpDelete("website-address/branch/{branchId}")]
        public Task<IActionResult> RemoveBranchWebsiteAddress(int branchId) => RemoveWebsiteAddress(branchId);

        private async Task<IActionResult> SetWebsiteAddress(int? branchId, SetStorefrontSubdomainDto dto)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });
            if (branchId != null && !await BranchBelongsToStore(branchId.Value, storeId.Value))
                return NotFound(new { Message = "Branch not found." });

            var (error, host) = await storefront.SetSubdomainAsync(storeId.Value, branchId, dto?.Subdomain);
            if (error != null)
                return BadRequest(new { Message = error });

            return Ok(new { Message = "Website address saved.", host, url = $"https://{host}/" });
        }

        private async Task<IActionResult> RemoveWebsiteAddress(int? branchId)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });
            if (branchId != null && !await BranchBelongsToStore(branchId.Value, storeId.Value))
                return NotFound(new { Message = "Branch not found." });

            var removed = await storefront.RemoveSubdomainAsync(storeId.Value, branchId);
            return removed
                ? Ok(new { Message = "Website address removed." })
                : NotFound(new { Message = "No website address is set." });
        }

        private Task<bool> BranchBelongsToStore(int branchId, int storeId) =>
            context.Branches.AnyAsync(b => b.Id == branchId && b.StoreId == storeId);

        // ════════════════════════════════════════════
        //  PUBLIC ENDPOINTS (for Buyers)
        // ════════════════════════════════════════════

        /// <summary>
        /// Which shop a storefront host belongs to (used by the storefront website on every page load).
        /// host = the full host, e.g. kumarbakery-thrissur.interface360.in (branch site)
        /// or kumarbakery.interface360.in (store site, which shows the branch picker).
        /// 404 when the host is unknown, or the store or branch is not taking online orders.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/resolve")]
        public async Task<IActionResult> ResolveStorefront([FromQuery] string host)
        {
            var shop = await storefront.ResolveAsync(host);
            if (shop == null)
                return NotFound(new { Message = "No online store at this address." });

            Response.Headers.CacheControl = "public, max-age=60";
            return Ok(shop);
        }

        /// <summary>
        /// Get stores with online store enabled (public - for buyers to browse).
        /// If lat/lng provided, only returns stores that can deliver to that location.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/stores")]
        public async Task<IActionResult> GetOnlineStores([FromQuery] string? city = null, [FromQuery] double? lat = null, [FromQuery] double? lng = null)
        {
            var query = context.OnlineStoreSettings
                .Where(s => s.IsOnlineStoreEnabled)
                .Join(context.Stores,
                    oss => oss.StoreId,
                    store => store.Id,
                    (oss, store) => new { oss, store })
                .Join(context.Branches,
                    x => x.oss.BranchId,
                    branch => branch.Id,
                    (x, branch) => new { x.oss, x.store, branch });

            if (!string.IsNullOrWhiteSpace(city))
            {
                query = query.Where(x => x.branch.City != null && x.branch.City.Contains(city));
            }

            var storesRaw = await query.Select(x => new
            {
                StoreId = x.store.Id,
                BranchId = x.branch.Id,
                StoreName = x.store.StoreName,
                BranchName = x.branch.BranchName,
                Address = x.branch.Address,
                City = x.branch.City,
                State = x.branch.State,
                Logo = x.store.Logo,
                StoreDescription = x.oss.StoreDescription,
                BannerImageUrl = x.oss.BannerImageUrl,
                MinimumOrderAmount = x.oss.MinimumOrderAmount,
                AcceptCOD = x.oss.AcceptCOD,
                // The switch alone isn't enough: the branch needs its own Razorpay account or the store's default.
                AcceptOnlinePayment = x.oss.AcceptOnlinePayment
                    && context.PaymentGatewayAccounts.Any(a => a.IsActive && a.StoreId == x.store.Id
                        && (a.BranchId == x.branch.Id || a.BranchId == null)),
                StoreOpenTime = x.oss.StoreOpenTime,
                StoreCloseTime = x.oss.StoreCloseTime,
                EstimatedDeliveryMinutes = x.oss.EstimatedDeliveryMinutes
            }).ToListAsync();

            // If buyer provides GPS, filter stores that have at least one delivery area covering that location
            if (lat.HasValue && lng.HasValue)
            {
                var deliverableBranchIds = await context.DeliveryAreas
                    .Where(a => a.IsActive && a.Latitude != null && a.Longitude != null)
                    .ToListAsync();

                var matchingBranchIds = deliverableBranchIds
                    .Where(a => CalculateDistanceKm(lat.Value, lng.Value, a.Latitude!.Value, a.Longitude!.Value) <= a.RadiusKm)
                    .Select(a => a.BranchId)
                    .Distinct()
                    .ToHashSet();

                storesRaw = storesRaw.Where(s => matchingBranchIds.Contains(s.BranchId)).ToList();
            }

            return Ok(storesRaw);
        }

        /// <summary>
        /// Check if delivery is available at a specific GPS location.
        /// Returns all stores/branches that can deliver, with area details.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/check-delivery")]
        public async Task<IActionResult> CheckDelivery([FromQuery] double lat, [FromQuery] double lng)
        {
            var allAreas = await context.DeliveryAreas
                .Where(a => a.IsActive && a.Latitude != null && a.Longitude != null)
                .Join(context.OnlineStoreSettings.Where(s => s.IsOnlineStoreEnabled),
                    area => new { area.StoreId, area.BranchId },
                    oss => new { oss.StoreId, oss.BranchId },
                    (area, oss) => area)
                .ToListAsync();

            var matchingAreas = allAreas
                .Select(a => new
                {
                    Area = a,
                    DistanceKm = CalculateDistanceKm(lat, lng, a.Latitude!.Value, a.Longitude!.Value)
                })
                .Where(x => x.DistanceKm <= x.Area.RadiusKm)
                .OrderBy(x => x.DistanceKm)
                .ToList();

            if (matchingAreas.Count == 0)
                return Ok(new { isDeliverable = false, message = "Sorry, delivery is not available at your location.", areas = Array.Empty<object>() });

            // Get store/branch info for matching areas
            var branchIds = matchingAreas.Select(x => x.Area.BranchId).Distinct().ToList();
            var branches = await context.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id);

            var storeIds = matchingAreas.Select(x => x.Area.StoreId).Distinct().ToList();
            var stores = await context.Stores
                .Where(s => storeIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id);

            // Get online store settings for banner image
            var storeSettings = await context.OnlineStoreSettings
                .Where(s => branchIds.Contains(s.BranchId) && storeIds.Contains(s.StoreId))
                .ToDictionaryAsync(s => s.BranchId);

            var result = matchingAreas
                .GroupBy(x => new { x.Area.StoreId, x.Area.BranchId })
                .Where(g =>
                {
                    // Filter out stores that are currently closed
                    var branchId = g.Key.BranchId;
                    if (!storeSettings.ContainsKey(branchId)) return false;
                    var settings = storeSettings[branchId];
                    if (settings.StoreOpenTime == null || settings.StoreCloseTime == null) return true; // No schedule set = always open
                    var now = DateTimeHelper.Now(tenantService.GetCountryCode()).TimeOfDay;
                    var open = settings.StoreOpenTime.Value;
                    var close = settings.StoreCloseTime.Value;
                    // Handle overnight schedules (e.g. 09:00 – 02:00 next day)
                    return close > open
                        ? now >= open && now <= close          // same-day: 09:00–23:59
                        : now >= open || now <= close;         // overnight: 09:00–02:00
                })
                .Select(g =>
                {
                    var nearest = g.OrderBy(x => x.DistanceKm).First();
                    var settings = storeSettings.ContainsKey(nearest.Area.BranchId) ? storeSettings[nearest.Area.BranchId] : null;
                    return new
                    {
                        nearest.Area.StoreId,
                        nearest.Area.BranchId,
                        StoreName = stores.ContainsKey(nearest.Area.StoreId) ? stores[nearest.Area.StoreId].StoreName : "",
                        BranchName = branches.ContainsKey(nearest.Area.BranchId) ? branches[nearest.Area.BranchId].BranchName : "",
                        Logo = stores.ContainsKey(nearest.Area.StoreId) ? stores[nearest.Area.StoreId].Logo : null,
                        BannerImageUrl = settings?.BannerImageUrl,
                        StoreDescription = settings?.StoreDescription,
                        StoreOpenTime = settings?.StoreOpenTime?.ToString(@"hh\:mm"),
                        StoreCloseTime = settings?.StoreCloseTime?.ToString(@"hh\:mm"),
                        nearest.Area.AreaName,
                        nearest.Area.DeliveryCharge,
                        nearest.Area.EstimatedDeliveryMinutes,
                        DeliveryTimeText = DeliveryRules.TimeText(nearest.Area),
                        nearest.Area.DeliveryMethod,
                        nearest.Area.MinimumOrderAmount,
                        DeliveryTypes = g.SelectMany(x => x.Area.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)).Distinct().ToList(),
                        DistanceKm = Math.Round(nearest.DistanceKm, 2)
                    };
                })
                .OrderBy(x => x.DistanceKm)
                .ToList();

            if (result.Count == 0)
                return Ok(new { isDeliverable = false, message = "Sorry, delivery is not available at your location right now.", areas = Array.Empty<object>() });

            return Ok(new { isDeliverable = true, message = "Delivery available!", areas = result });
        }

        /// <summary>
        /// Get delivery areas for a specific branch (public - for buyers)
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/delivery-areas/{branchId}")]
        public async Task<IActionResult> GetPublicDeliveryAreas(int branchId, [FromQuery] double? lat = null, [FromQuery] double? lng = null)
        {
            var areasQuery = context.DeliveryAreas
                .Where(a => a.BranchId == branchId && a.IsActive);

            var areas = await areasQuery.ToListAsync();

            var result = areas.Select(a =>
            {
                double? distanceKm = null;
                bool? isInRange = null;

                if (lat.HasValue && lng.HasValue && a.Latitude.HasValue && a.Longitude.HasValue)
                {
                    distanceKm = Math.Round(CalculateDistanceKm(lat.Value, lng.Value, a.Latitude.Value, a.Longitude.Value), 2);
                    isInRange = distanceKm <= a.RadiusKm;
                }

                return new
                {
                    a.Id,
                    a.AreaName,
                    a.DeliveryCharge,
                    a.EstimatedDeliveryMinutes,
                    a.MinimumOrderAmount,
                    DeliveryTypes = a.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                    DistanceKm = distanceKm,
                    IsInRange = isInRange,
                    a.CoverageType,
                    States = DeliveryRules.SplitStates(a.States),
                    a.DeliveryMethod,
                    DeliveryTimeText = DeliveryRules.TimeText(a)
                };
            });

            return Ok(result);
        }

        /// <summary>
        /// Checkout (storefront "Delivery details" step): how this branch can get an order to the shopper.
        /// Delivery: for each method (local delivery, courier) the cheapest active rule that covers the address
        /// (state and/or location), with its charge and time. Pickup: when the branch allows store pickup.
        /// subtotal: the cart value, to report each rule's minimum order. 404 when the branch's online store is off.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/delivery-options/{branchId}")]
        public async Task<IActionResult> GetDeliveryOptions(
            int branchId,
            [FromQuery] string? state = null,
            [FromQuery] double? lat = null,
            [FromQuery] double? lng = null,
            [FromQuery] decimal? subtotal = null)
        {
            var settings = await context.OnlineStoreSettings
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.IsOnlineStoreEnabled);
            if (settings == null)
                return NotFound(new { Message = "This branch is not taking online orders." });

            if (lat is < -90 or > 90 || lng is < -180 or > 180)
                return BadRequest(new { Message = "Invalid location." });

            var rules = await context.DeliveryAreas
                .Where(a => a.BranchId == branchId && a.IsActive)
                .ToListAsync();

            static decimal Fee(DeliveryArea a) => a.DeliveryCharge + (a.HandlingFee ?? 0);
            bool Usable(DeliveryArea a) => subtotal == null || subtotal >= a.MinimumOrderAmount;

            var covering = rules.Where(a => DeliveryRules.Covers(a, state, lat, lng)).ToList();

            // A rule is not worth showing when another usable rule of the same method is no dearer and no slower
            // (and is strictly better, or `a` can't be used, or it's an exact tie and `b` came first).
            bool BeatenBy(DeliveryArea a, DeliveryArea b)
            {
                if (b.Id == a.Id || b.DeliveryMethod != a.DeliveryMethod || !Usable(b)) return false;
                if (Fee(b) > Fee(a) || b.EstimatedDeliveryMinutes > a.EstimatedDeliveryMinutes) return false;
                var strictlyBetter = Fee(b) < Fee(a) || b.EstimatedDeliveryMinutes < a.EstimatedDeliveryMinutes;
                return strictlyBetter || !Usable(a) || b.Id < a.Id;
            }

            var delivery = covering
                .Where(a => !covering.Any(b => BeatenBy(a, b)))
                .OrderBy(a => a.DeliveryMethod == DeliveryMethods.LocalDelivery ? 0 : 1)
                .ThenBy(a => Usable(a) ? 0 : 1)
                .ThenBy(Fee)
                .ThenBy(a => a.EstimatedDeliveryMinutes)
                .Select(a => new
                {
                    RuleId = a.Id,
                    a.DeliveryMethod,
                    a.AreaName,
                    a.DeliveryCharge,
                    HandlingFee = a.HandlingFee ?? 0,
                    DeliveryTimeText = DeliveryRules.TimeText(a),
                    a.MinimumOrderAmount,
                    MeetsMinimum = Usable(a)
                })
                .ToList();

            // The branch has "within N km" rules, but the address has no location to check them against.
            var needsLocation = (lat == null || lng == null)
                && rules.Any(a => a.CoverageType == DeliveryCoverageTypes.Radius && a.Latitude.HasValue && a.Longitude.HasValue);

            object? pickup = null;
            if (settings.AllowStorePickup)
            {
                var branch = await context.Branches.Where(b => b.Id == branchId)
                    .Select(b => new { b.BranchName, b.Address, b.City, b.State, b.Pincode })
                    .FirstOrDefaultAsync();
                var parts = new[] { branch?.Address, branch?.City, branch?.State, branch?.Pincode }
                    .Where(p => !string.IsNullOrWhiteSpace(p));
                pickup = new
                {
                    BranchName = branch?.BranchName,
                    Address = string.Join(", ", parts),
                    ReadyText = DeliveryRules.PickupReadyText(settings.PickupReadyMinutes)
                };
            }

            return Ok(new
            {
                Delivery = delivery,
                Pickup = pickup,
                NeedsLocation = needsLocation,
                HasDeliveryRules = rules.Count > 0
            });
        }

        // ════════════════════════════════════════════
        //  HELPER: Haversine Distance Formula
        // ════════════════════════════════════════════

        private static double CalculateDistanceKm(double lat1, double lng1, double lat2, double lng2)
        {
            const double EarthRadiusKm = 6371.0;

            var dLat = DegreesToRadians(lat2 - lat1);
            var dLng = DegreesToRadians(lng2 - lng1);

            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                    Math.Sin(dLng / 2) * Math.Sin(dLng / 2);

            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return EarthRadiusKm * c;
        }

        private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
    }
}
