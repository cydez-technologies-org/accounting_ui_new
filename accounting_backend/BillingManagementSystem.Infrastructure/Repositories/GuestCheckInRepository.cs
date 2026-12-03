using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class GuestCheckInRepository : IGuestCheckInRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public GuestCheckInRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<(IEnumerable<GuestCheckIn> Items, int TotalCount)> GetAllAsync(int page, int pageSize, CheckInStatus? status = null, int? branchId = null, string? search = null, int? roomId = null)
        {
            var query = _context.GuestCheckIns
                .Include(c => c.Branch)
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService);

            if (status.HasValue)
                query = query.Where(c => c.Status == status.Value);

            if (branchId.HasValue)
                query = query.Where(c => c.BranchId == branchId.Value);

            if (roomId.HasValue)
                query = query.Where(c => c.RoomId == roomId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c =>
                    c.GuestName.ToLower().Contains(s) ||
                    c.GuestPhone.Contains(s) ||
                    c.CheckInNo.ToLower().Contains(s) ||
                    (c.Room != null && c.Room.RoomNo.ToLower().Contains(s)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<GuestCheckIn?> GetByRoomIdAsync(int roomId)
        {
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // First try to find the current active check-in (CheckInDate <= now)
            var current = await _context.GuestCheckIns
                .Include(c => c.Branch)
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService)
                .Where(c => c.RoomId == roomId && c.Status == CheckInStatus.CheckedIn && c.CheckInDate <= now)
                .OrderByDescending(c => c.CheckInDate)
                .FirstOrDefaultAsync();

            if (current != null) return current;

            // Fall back to the earliest future booking (advance booking)
            return await _context.GuestCheckIns
                .Include(c => c.Branch)
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService)
                .Where(c => c.RoomId == roomId && c.Status == CheckInStatus.CheckedIn && c.CheckInDate > now)
                .OrderBy(c => c.CheckInDate)
                .FirstOrDefaultAsync();
        }

        public async Task<GuestCheckIn?> GetByIdAsync(int id)
        {
            return await _context.GuestCheckIns
                .Include(c => c.Branch)
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<GuestCheckIn?> GetByCheckInNoAsync(string checkInNo)
        {
            return await _context.GuestCheckIns
                .Include(c => c.Branch)
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.CheckInNo == checkInNo);
        }

        public async Task AddAsync(GuestCheckIn checkIn)
        {
            _context.GuestCheckIns.Add(checkIn);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(GuestCheckIn checkIn)
        {
            _context.GuestCheckIns.Update(checkIn);
            await _context.SaveChangesAsync();
        }

        public async Task<string> GenerateCheckInNoAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var lastCheckIn = await _context.GuestCheckIns
                .Where(c => c.StoreId == storeId)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync();

            if (lastCheckIn == null)
                return "CI001";

            var lastNo = lastCheckIn.CheckInNo.Replace("CI", "");
            if (int.TryParse(lastNo, out var num))
                return $"CI{(num + 1).ToString().PadLeft(3, '0')}";

            return $"CI{(_context.GuestCheckIns.Count(c => c.StoreId == storeId) + 1).ToString().PadLeft(3, '0')}";
        }

        public async Task<string> GenerateGroupIdAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var lastGroup = await _context.GuestCheckIns
                .Where(c => c.StoreId == storeId && c.GroupId != null)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync();

            if (lastGroup == null || string.IsNullOrEmpty(lastGroup.GroupId))
                return "GRP001";

            var lastNo = lastGroup.GroupId.Replace("GRP", "");
            if (int.TryParse(lastNo, out var num))
                return $"GRP{(num + 1).ToString().PadLeft(3, '0')}";

            return $"GRP{(_context.GuestCheckIns.Where(c => c.StoreId == storeId && c.GroupId != null).Select(c => c.GroupId).Distinct().Count() + 1).ToString().PadLeft(3, '0')}";
        }

        public async Task<IEnumerable<GuestCheckIn>> GetByGroupIdAsync(string groupId)
        {
            return await _context.GuestCheckIns
                .Include(c => c.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .FilterByTenant(_tenantService)
                .Where(c => c.GroupId == groupId)
                .OrderBy(c => c.Id)
                .ToListAsync();
        }
    }
}
