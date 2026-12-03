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
    public class OnlineStoreController(ApplicationDbContext context, IWebHostEnvironment env, ITenantService tenantService) : ControllerBase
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
                    AutoAcceptOrders = false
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
                settings.StoreDescription = dto.StoreDescription;
                settings.ContactPhoneNumber = dto.ContactPhoneNumber;
                settings.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            }

            await context.SaveChangesAsync();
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
                .Select(a => new
                {
                    a.Id,
                    a.AreaName,
                    a.Latitude,
                    a.Longitude,
                    a.RadiusKm,
                    a.DeliveryCharge,
                    a.HandlingFee,
                    a.EstimatedDeliveryMinutes,
                    a.MinimumOrderAmount,
                    a.IsActive,
                    a.DeliveryTypes
                })
                .ToListAsync())
                .Select(a => new
                {
                    a.Id,
                    a.AreaName,
                    a.Latitude,
                    a.Longitude,
                    a.RadiusKm,
                    a.DeliveryCharge,
                    a.HandlingFee,
                    a.EstimatedDeliveryMinutes,
                    a.MinimumOrderAmount,
                    a.IsActive,
                    DeliveryTypes = a.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()
                })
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
                .Select(a => new DeliveryAreaDto
                {
                    Id = a.Id,
                    StoreId = a.StoreId,
                    BranchId = a.BranchId,
                    CustomerAreaId = a.CustomerAreaId,
                    AreaName = a.AreaName,
                    DeliveryCharge = a.DeliveryCharge,
                    HandlingFee = a.HandlingFee,
                    EstimatedDeliveryMinutes = a.EstimatedDeliveryMinutes,
                    MinimumOrderAmount = a.MinimumOrderAmount,
                    IsActive = a.IsActive,
                    Latitude = a.Latitude,
                    Longitude = a.Longitude,
                    RadiusKm = a.RadiusKm,
                    DeliveryTypes = a.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()
                })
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

            var area = new DeliveryArea
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                CustomerAreaId = dto.CustomerAreaId,
                AreaName = dto.AreaName,
                DeliveryCharge = dto.DeliveryCharge,
                HandlingFee = dto.HandlingFee,
                EstimatedDeliveryMinutes = dto.EstimatedDeliveryMinutes,
                MinimumOrderAmount = dto.MinimumOrderAmount,
                IsActive = dto.IsActive,
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                RadiusKm = dto.RadiusKm,
                DeliveryTypes = string.Join(",", dto.DeliveryTypes),
                CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
            };

            context.DeliveryAreas.Add(area);
            await context.SaveChangesAsync();

            return Ok(new DeliveryAreaDto
            {
                Id = area.Id,
                StoreId = area.StoreId,
                BranchId = area.BranchId,
                CustomerAreaId = area.CustomerAreaId,
                AreaName = area.AreaName,
                DeliveryCharge = area.DeliveryCharge,
                HandlingFee = area.HandlingFee,
                EstimatedDeliveryMinutes = area.EstimatedDeliveryMinutes,
                MinimumOrderAmount = area.MinimumOrderAmount,
                IsActive = area.IsActive,
                Latitude = area.Latitude,
                Longitude = area.Longitude,
                RadiusKm = area.RadiusKm,
                DeliveryTypes = area.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList()
            });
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

            area.AreaName = dto.AreaName;
            area.DeliveryCharge = dto.DeliveryCharge;
            area.HandlingFee = dto.HandlingFee;
            area.EstimatedDeliveryMinutes = dto.EstimatedDeliveryMinutes;
            area.MinimumOrderAmount = dto.MinimumOrderAmount;
            area.IsActive = dto.IsActive;
            area.Latitude = dto.Latitude;
            area.Longitude = dto.Longitude;
            area.RadiusKm = dto.RadiusKm;
            area.DeliveryTypes = string.Join(",", dto.DeliveryTypes);

            await context.SaveChangesAsync();
            return Ok(new { Message = "Delivery area updated successfully." });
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
        //  PUBLIC ENDPOINTS (for Buyers)
        // ════════════════════════════════════════════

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
                AcceptOnlinePayment = x.oss.AcceptOnlinePayment,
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
                    IsInRange = isInRange
                };
            });

            return Ok(result);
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
