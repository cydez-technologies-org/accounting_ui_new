using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class RoomRepository : IRoomRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public RoomRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        // Room Types
        public async Task<IEnumerable<RoomType>> GetAllRoomTypesAsync()
        {
            return await _context.RoomTypes
                .FilterByTenant(_tenantService)
                .OrderBy(rt => rt.Name)
                .ToListAsync();
        }

        public async Task<RoomType?> GetRoomTypeByIdAsync(int id)
        {
            return await _context.RoomTypes
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(rt => rt.Id == id);
        }

        public async Task AddRoomTypeAsync(RoomType roomType)
        {
            _context.RoomTypes.Add(roomType);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateRoomTypeAsync(RoomType roomType)
        {
            _context.RoomTypes.Update(roomType);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteRoomTypeAsync(RoomType roomType)
        {
            _context.RoomTypes.Remove(roomType);
            await _context.SaveChangesAsync();
        }

        // Rooms
        public async Task<(IEnumerable<Room> Items, int TotalCount)> GetAllRoomsAsync(int page, int pageSize, int? branchId = null, RoomStatus? status = null, int? roomTypeId = null, string? floor = null, string? search = null)
        {
            var query = _context.Rooms
                .Include(r => r.Branch)
                .Include(r => r.RoomType)
                .FilterByTenant(_tenantService);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            if (status.HasValue)
                query = query.Where(r => r.Status == status.Value);

            if (roomTypeId.HasValue)
                query = query.Where(r => r.RoomTypeId == roomTypeId.Value);

            if (!string.IsNullOrWhiteSpace(floor))
                query = query.Where(r => r.Floor != null && r.Floor.ToLower() == floor.Trim().ToLower());

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(r =>
                    r.RoomNo.ToLower().Contains(s) ||
                    (r.RoomType != null && r.RoomType.Name.ToLower().Contains(s)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(r => r.Floor)
                .ThenBy(r => r.RoomNo.Length)
                .ThenBy(r => r.RoomNo)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<IEnumerable<Room>> GetRoomsByBranchAsync(int? branchId = null, RoomStatus? status = null, int? roomTypeId = null)
        {
            var query = _context.Rooms
                .Include(r => r.Branch)
                .Include(r => r.RoomType)
                .FilterByTenant(_tenantService);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            if (status.HasValue)
                query = query.Where(r => r.Status == status.Value);

            if (roomTypeId.HasValue)
                query = query.Where(r => r.RoomTypeId == roomTypeId.Value);

            return await query.OrderBy(r => r.RoomNo).ToListAsync();
        }

        public async Task<Room?> GetRoomByIdAsync(int id)
        {
            return await _context.Rooms
                .Include(r => r.Branch)
                .Include(r => r.RoomType)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task AddRoomAsync(Room room)
        {
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateRoomAsync(Room room)
        {
            _context.Rooms.Update(room);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteRoomAsync(Room room)
        {
            _context.Rooms.Remove(room);
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<string>> GetFloorsAsync(int? branchId = null)
        {
            var query = _context.Rooms
                .FilterByTenant(_tenantService)
                .Where(r => r.Floor != null && r.Floor != "");

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            return await query
                .Select(r => r.Floor!)
                .Distinct()
                .OrderBy(f => f)
                .ToListAsync();
        }

        public async Task<IEnumerable<GuestCheckIn>> GetOverlappingCheckInsAsync(IEnumerable<int> roomIds, DateTime fromDate, DateTime toDate)
        {
            var roomIdList = roomIds.ToList();
            return await _context.GuestCheckIns
                .FilterByTenant(_tenantService)
                .Where(c => roomIdList.Contains(c.RoomId)
                    && c.Status == CheckInStatus.CheckedIn
                    && c.CheckInDate.Date <= toDate.Date
                    && c.ExpectedCheckOutDate.Date >= fromDate.Date)
                .ToListAsync();
        }
    }
}
