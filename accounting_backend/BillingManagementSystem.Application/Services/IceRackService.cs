using BillingManagementSystem.Application.Dtos.IceRack;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class IceRackService : IIceRackService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public IceRackService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<List<IceRackDto>> GetAllAsync(int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _db.IceRacks
                .Where(x => x.StoreId == storeId && (branchId == null || x.BranchId == branchId))
                .OrderBy(x => x.RackId)
                .Select(x => new IceRackDto
                {
                    RackId = x.RackId,
                    BranchId = x.BranchId,
                    RackName = x.RackName,
                    SubRackCount = x.SubRacks.Count
                })
                .ToListAsync();
        }

        public async Task<IceRackDto?> GetByIdAsync(int rackId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var result = await _db.IceRacks
                .Where(x => x.RackId == rackId && x.StoreId == storeId)
                .Select(x => new IceRackDto
                {
                    RackId = x.RackId,
                    BranchId = x.BranchId,
                    RackName = x.RackName,
                    SubRackCount = x.SubRacks.Count
                })
                .FirstOrDefaultAsync();

            return result;
        }

        public async Task<IceRackDto> CreateAsync(SaveIceRackDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = new IceRack
            {
                StoreId = storeId,
                BranchId = dto.BranchId,
                RackName = dto.RackName,
                SubRackCount = dto.SubRackCount
            };

            // Auto-generate sub-racks named {RackName}{1..SubRackCount}, e.g. R1, R2 ... R18 ..R20
            for (var i = 1; i <= dto.SubRackCount; i++)
            {
                entity.SubRacks.Add(new SubRack
                {
                    StoreId = storeId,
                    SubRackName = $"{dto.RackName}{i}"
                });
            }

            _db.IceRacks.Add(entity);
            await _db.SaveChangesAsync();

            return new IceRackDto
            {
                RackId = entity.RackId,
                BranchId = entity.BranchId,
                RackName = entity.RackName,
                SubRackCount = entity.SubRackCount
            };
        }

        public async Task<IceRackDto?> UpdateAsync(int rackId, SaveIceRackDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.IceRacks
                .Include(x => x.SubRacks)
                .FirstOrDefaultAsync(x => x.RackId == rackId && x.StoreId == storeId);

            if (entity == null)
                return null;

            entity.BranchId = dto.BranchId;
            entity.RackName = dto.RackName;
            entity.SubRackCount = dto.SubRackCount;

            // Resync sub-racks to match the new name and count (e.g. AB1 ... AB20).
            var ordered = entity.SubRacks.OrderBy(s => s.SubRackId).ToList();
            for (var i = 1; i <= dto.SubRackCount; i++)
            {
                if (i <= ordered.Count)
                {
                    ordered[i - 1].SubRackName = $"{dto.RackName}{i}";
                }
                else
                {
                    entity.SubRacks.Add(new SubRack
                    {
                        StoreId = storeId,
                        SubRackName = $"{dto.RackName}{i}"
                    });
                }
            }

            // Remove extra sub-racks when the count is decreased.
            for (var i = ordered.Count; i > dto.SubRackCount; i--)
            {
                _db.SubRacks.Remove(ordered[i - 1]);
            }

            await _db.SaveChangesAsync();

            return new IceRackDto
            {
                RackId = entity.RackId,
                BranchId = entity.BranchId,
                RackName = entity.RackName,
                SubRackCount = entity.SubRackCount
            };
        }

        public async Task<bool> DeleteAsync(int rackId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.IceRacks
                .FirstOrDefaultAsync(x => x.RackId == rackId && x.StoreId == storeId);

            if (entity == null)
                return false;

            _db.IceRacks.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<List<IceProductionDashboardDto>> GetDashboardAsync(int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var racks = await _db.IceRacks
                .Where(x => x.StoreId == storeId && (branchId == null || x.BranchId == branchId))
                .OrderBy(x => x.RackId)
                .Include(x => x.SubRacks)
                .ToListAsync();

            if (racks.Count == 0)
                return new List<IceProductionDashboardDto>();

            var timings = await _db.IceProductionTimings
                .Where(t => t.StoreId == storeId)
                .ToListAsync();

            // Latest fill (production start) time per sub-rack, taken from active sales that selected it.
            var sales = await _db.SalesHeaders
                .Where(s => s.StoreId == storeId
                    && (branchId == null || s.BranchId == branchId)
                    && s.Status == InvoiceStatus.Active
                    && s.IceProductionRack != null)
                .Select(s => new { s.IceProductionRack, s.CreatedAt })
                .ToListAsync();

            var fillTimes = new Dictionary<int, DateTime>();
            foreach (var s in sales)
            {
                if (string.IsNullOrWhiteSpace(s.IceProductionRack))
                    continue;

                foreach (var part in s.IceProductionRack.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (int.TryParse(part, out var id)
                        && (!fillTimes.TryGetValue(id, out var existing) || s.CreatedAt > existing))
                    {
                        fillTimes[id] = s.CreatedAt;
                    }
                }
            }

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            return racks.Select(rack =>
            {
                var timing = timings.FirstOrDefault(t => t.BranchId == rack.BranchId)
                             ?? timings.FirstOrDefault(t => t.BranchId == null);

                return new IceProductionDashboardDto
                {
                    RackId = rack.RackId,
                    BranchId = rack.BranchId,
                    RackName = rack.RackName,
                    SubRacks = rack.SubRacks
                        .OrderBy(s => s.SubRackId)
                        .Select(s =>
                        {
                            double? elapsed = fillTimes.TryGetValue(s.SubRackId, out var ft)
                                ? Math.Max(0, (now - ft).TotalHours)
                                : (double?)null;

                            var info = ComputeIceStatus(elapsed, timing);

                            return new DashboardSubRackDto
                            {
                                SubRackId = s.SubRackId,
                                SubRackName = s.SubRackName,
                                SubRackColor = info.Color,
                                SubRackStatus = info.Status,
                                Stage = info.Stage,
                                HalfProductionWaitingHour = info.HalfWait,
                                FullProductionWaitingHour = info.FullWait
                            };
                        })
                        .ToList()
                };
            }).ToList();
        }

        // Maps elapsed hours since fill to color/status/stage and remaining wait to each milestone.
        private static (string Color, string Status, int Stage, string? HalfWait, string? FullWait) ComputeIceStatus(double? elapsedHours, IceProductionTiming? timing)
        {
            // Green / ready: never filled, no timing configured, or full production reached.
            if (elapsedHours == null || timing == null || elapsedHours.Value >= timing.FullProductionFromHour)
                return ("Green", "Readytosale", 3, null, null);

            var h = elapsedHours.Value;

            if (h >= timing.HalfProductionFromHour)
            {
                var toFull = Math.Max(0, timing.FullProductionFromHour - h);
                return ("Yellow", "Half Production", 2, null, FormatWait(toFull));
            }

            var remHalf = Math.Max(0, timing.HalfProductionFromHour - h);
            var remFull = Math.Max(0, timing.FullProductionFromHour - h);
            return ("Red", "Not Saleable", 1, FormatWait(remHalf), FormatWait(remFull));
        }

        // Formats a remaining duration (in hours) as "X hour Y minute" / "Y minute".
        private static string FormatWait(double remainingHours)
        {
            var totalMinutes = (int)Math.Round(remainingHours * 60);
            if (totalMinutes <= 0)
                return "0 minute";

            var hours = totalMinutes / 60;
            var minutes = totalMinutes % 60;

            if (hours == 0)
                return $"{minutes} minute";
            if (minutes == 0)
                return $"{hours} hour";
            return $"{hours} hour {minutes} minute";
        }
    }
}
