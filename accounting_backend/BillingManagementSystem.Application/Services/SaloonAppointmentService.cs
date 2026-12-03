using BillingManagementSystem.Application.Dtos.SaloonAppointment;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace BillingManagementSystem.Application.Services
{
    public class SaloonAppointmentService : ISaloonAppointmentService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public SaloonAppointmentService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<SaloonAppointmentResultDto> CreateAsync(CreateSaloonAppointmentDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new SaloonAppointmentResultDto { Success = false, Message = "Store not found." };

            if (dto.Items == null || dto.Items.Count == 0)
                return new SaloonAppointmentResultDto { Success = false, Message = "At least one item is required." };

            var validation = ValidateAndCalcTimes(dto.AppointmentDate, dto.FromTime, dto.DurationHours,
                out int fromMinutes, out int toMinutes, out string fromNormalized, out string toNormalized);
            if (validation != null) return validation;

            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            if (await HasOverlapAsync(storeId.Value, dto.ChannelId, dto.AppointmentDate, fromMinutes, toMinutes, null))
                return new SaloonAppointmentResultDto
                {
                    Success = false,
                    Conflict = true,
                    Message = "The selected time slot is already booked. Please choose another time."
                };

            var referenceNo = await GenerateReferenceNoAsync(storeId.Value, branchId);

            var header = new SaloonAppointmentHeader
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                CustomerId = dto.CustomerId,
                ChannelId = dto.ChannelId,
                ReferenceNo = referenceNo,
                AppointmentDate = dto.AppointmentDate,
                FromTime = fromNormalized,
                DurationHours = dto.DurationHours,
                ToTime = toNormalized,
                AdvanceAmount = dto.AdvanceAmount,
                AdvanceAmountMethod = dto.AdvanceAmountMethod,
                RemainingAmount = dto.RemainingAmount,
                RemainingAmountMethod = dto.RemainingAmountMethod,
                SubTotal = dto.SubTotal,
                TaxAmount = dto.TaxAmount,
                GrandTotal = dto.GrandTotal,
                Remarks = dto.Remarks,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "pending" : dto.Status,
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                SaloonAppointmentItems = dto.Items.Select(i => new SaloonAppointmentItem
                {
                    ItemId = i.ItemId,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Tax = i.Tax,
                    Amount = i.Amount
                }).ToList()
            };

            _db.SaloonAppointmentHeaders.Add(header);
            await _db.SaveChangesAsync();

            return new SaloonAppointmentResultDto
            {
                Success = true,
                Message = "Saloon appointment created successfully.",
                SaloonAppointmentId = header.Id,
                ReferenceNo = header.ReferenceNo
            };
        }

        public async Task<SaloonAppointmentResultDto> UpdateAsync(int id, UpdateSaloonAppointmentDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new SaloonAppointmentResultDto { Success = false, Message = "Store not found." };

            if (dto.Items == null || dto.Items.Count == 0)
                return new SaloonAppointmentResultDto { Success = false, Message = "At least one item is required." };

            var validation = ValidateAndCalcTimes(dto.AppointmentDate, dto.FromTime, dto.DurationHours,
                out int fromMinutes, out int toMinutes, out string fromNormalized, out string toNormalized);
            if (validation != null) return validation;

            var header = await _db.SaloonAppointmentHeaders
                .Include(h => h.SaloonAppointmentItems)
                .FirstOrDefaultAsync(h => h.Id == id && h.StoreId == storeId.Value);

            if (header == null)
                return new SaloonAppointmentResultDto { Success = false, Message = "Saloon appointment not found." };

            if (await HasOverlapAsync(storeId.Value, dto.ChannelId, dto.AppointmentDate, fromMinutes, toMinutes, id))
                return new SaloonAppointmentResultDto
                {
                    Success = false,
                    Conflict = true,
                    Message = "The selected time slot is already booked. Please choose another time."
                };

            header.CustomerId = dto.CustomerId;
            header.BranchId = dto.BranchId ?? header.BranchId;
            header.ChannelId = dto.ChannelId;
            header.AppointmentDate = dto.AppointmentDate;
            header.FromTime = fromNormalized;
            header.DurationHours = dto.DurationHours;
            header.ToTime = toNormalized;
            header.AdvanceAmount = dto.AdvanceAmount;
            header.AdvanceAmountMethod = dto.AdvanceAmountMethod;
            header.RemainingAmount = dto.RemainingAmount;
            header.RemainingAmountMethod = dto.RemainingAmountMethod;
            header.SubTotal = dto.SubTotal;
            header.TaxAmount = dto.TaxAmount;
            header.GrandTotal = dto.GrandTotal;
            header.Remarks = dto.Remarks;
            if (!string.IsNullOrWhiteSpace(dto.Status))
                header.Status = dto.Status;
            header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            if (header.SaloonAppointmentItems != null && header.SaloonAppointmentItems.Count > 0)
                _db.SaloonAppointmentItems.RemoveRange(header.SaloonAppointmentItems);

            header.SaloonAppointmentItems = dto.Items.Select(i => new SaloonAppointmentItem
            {
                ItemId = i.ItemId,
                Quantity = i.Quantity,
                Rate = i.Rate,
                Tax = i.Tax,
                Amount = i.Amount
            }).ToList();

            await _db.SaveChangesAsync();

            return new SaloonAppointmentResultDto
            {
                Success = true,
                Message = "Saloon appointment updated successfully.",
                SaloonAppointmentId = header.Id,
                ReferenceNo = header.ReferenceNo
            };
        }

        public async Task<SaloonAppointmentResultDto> CompleteAsync(int id, CompleteSaloonAppointmentDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new SaloonAppointmentResultDto { Success = false, Message = "Store not found." };

            var header = await _db.SaloonAppointmentHeaders
                .FirstOrDefaultAsync(h => h.Id == id && h.StoreId == storeId.Value);

            if (header == null)
                return new SaloonAppointmentResultDto { Success = false, Message = "Saloon appointment not found." };

            header.RemainingAmount = dto.RemainingAmount;
            header.RemainingAmountMethod = dto.RemainingAmountMethod;
            header.Status = string.IsNullOrWhiteSpace(dto.Status) ? "completed" : dto.Status;
            header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();

            return new SaloonAppointmentResultDto
            {
                Success = true,
                Message = "Saloon appointment completed successfully.",
                SaloonAppointmentId = header.Id,
                ReferenceNo = header.ReferenceNo
            };
        }

        public async Task<SaloonAppointmentResultDto> DeleteAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new SaloonAppointmentResultDto { Success = false, Message = "Store not found." };

            var header = await _db.SaloonAppointmentHeaders
                .FirstOrDefaultAsync(h => h.Id == id && h.StoreId == storeId.Value);

            if (header == null)
                return new SaloonAppointmentResultDto { Success = false, Message = "Saloon appointment not found." };

            _db.SaloonAppointmentHeaders.Remove(header);
            await _db.SaveChangesAsync();

            return new SaloonAppointmentResultDto
            {
                Success = true,
                Message = "Saloon appointment deleted successfully.",
                SaloonAppointmentId = id,
                ReferenceNo = header.ReferenceNo
            };
        }

        public async Task<SaloonAppointmentDto?> GetByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var header = await _db.SaloonAppointmentHeaders
                .Include(h => h.Customer)
                .Include(h => h.Channel)
                .Include(h => h.SaloonAppointmentItems!)
                    .ThenInclude(i => i.Item)
                .FirstOrDefaultAsync(h => h.Id == id && h.StoreId == storeId);

            if (header == null) return null;
            return MapToDto(header);
        }

        public async Task<IEnumerable<SaloonAppointmentDto>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var query = _db.SaloonAppointmentHeaders
                .Include(h => h.Customer)
                .Include(h => h.Channel)
                .Include(h => h.SaloonAppointmentItems!)
                    .ThenInclude(i => i.Item)
                .Where(h => h.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(h => h.BranchId == branchId.Value);

            var list = await query.OrderByDescending(h => h.Id).ToListAsync();
            return list.Select(MapToDto);
        }

        public async Task<IEnumerable<SaloonAppointmentDto>> GetByDateAsync(DateTime date)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            var day = date.Date;

            var query = _db.SaloonAppointmentHeaders
                .Include(h => h.Customer)
                .Include(h => h.Channel)
                .Include(h => h.SaloonAppointmentItems!)
                    .ThenInclude(i => i.Item)
                .Where(h => h.StoreId == storeId && h.AppointmentDate.Date == day);

            if (branchId.HasValue)
                query = query.Where(h => h.BranchId == branchId.Value);

            var list = await query.OrderBy(h => h.AppointmentDate).ToListAsync();
            return list.Select(MapToDto);
        }

        public async Task<IEnumerable<SaloonAppointmentDto>> GetByMonthAsync(int year, int month)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var query = _db.SaloonAppointmentHeaders
                .Include(h => h.Customer)
                .Include(h => h.Channel)
                .Include(h => h.SaloonAppointmentItems!)
                    .ThenInclude(i => i.Item)
                .Where(h => h.StoreId == storeId
                    && h.AppointmentDate.Year == year
                    && h.AppointmentDate.Month == month);

            if (branchId.HasValue)
                query = query.Where(h => h.BranchId == branchId.Value);

            var list = await query.OrderBy(h => h.AppointmentDate).ToListAsync();
            return list.Select(MapToDto);
        }

        private static SaloonAppointmentDto MapToDto(SaloonAppointmentHeader header)
        {
            return new SaloonAppointmentDto
            {
                Id = header.Id,
                ReferenceNo = header.ReferenceNo,
                CustomerId = header.CustomerId,
                CustomerName = header.Customer?.Name,
                BranchId = header.BranchId,
                ChannelId = header.ChannelId,
                ChannelName = header.Channel?.ChannelName,
                AppointmentDate = header.AppointmentDate,
                FromTime = header.FromTime,
                DurationHours = header.DurationHours,
                ToTime = header.ToTime,
                AdvanceAmount = header.AdvanceAmount,
                AdvanceAmountMethod = header.AdvanceAmountMethod,
                RemainingAmount = header.RemainingAmount,
                RemainingAmountMethod = header.RemainingAmountMethod,
                SubTotal = header.SubTotal,
                TaxAmount = header.TaxAmount,
                GrandTotal = header.GrandTotal,
                Remarks = header.Remarks,
                Status = header.Status,
                CreatedAt = header.CreatedAt,
                Items = header.SaloonAppointmentItems?.Select(i => new SaloonAppointmentItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Tax = i.Tax,
                    Amount = i.Amount
                }).ToList() ?? new List<SaloonAppointmentItemDto>()
            };
        }

        // Validates the request and computes the normalized from/to times. Returns null when valid.
        private static SaloonAppointmentResultDto? ValidateAndCalcTimes(
            DateTime appointmentDate, string? fromTime, decimal durationHours,
            out int fromMinutes, out int toMinutes, out string fromNormalized, out string toNormalized)
        {
            fromMinutes = 0;
            toMinutes = 0;
            fromNormalized = string.Empty;
            toNormalized = string.Empty;

            if (appointmentDate == default)
                return new SaloonAppointmentResultDto { Success = false, Message = "Appointment date is required." };

            if (!TryParseTimeToMinutes(fromTime, out fromMinutes))
                return new SaloonAppointmentResultDto { Success = false, Message = "A valid fromTime (HH:mm) is required." };

            if (durationHours <= 0)
                return new SaloonAppointmentResultDto { Success = false, Message = "Duration hours must be greater than 0." };

            toMinutes = fromMinutes + (int)Math.Round(durationHours * 60);
            fromNormalized = FormatMinutes(fromMinutes);
            toNormalized = FormatMinutes(toMinutes);
            return null;
        }

        // Overlap rule: newFrom < existingTo AND newTo > existingFrom (touching edges are allowed).
        private async Task<bool> HasOverlapAsync(
            int? storeId, int? channelId, DateTime appointmentDate,
            int newFromMinutes, int newToMinutes, int? excludeId)
        {
            var day = appointmentDate.Date;

            var candidates = await _db.SaloonAppointmentHeaders
                .Where(h => h.StoreId == storeId
                    && h.ChannelId == channelId
                    && h.AppointmentDate.Date == day
                    && h.Status != "cancelled"
                    && (excludeId == null || h.Id != excludeId))
                .Select(h => new { h.FromTime, h.DurationHours })
                .ToListAsync();

            foreach (var c in candidates)
            {
                if (!TryParseTimeToMinutes(c.FromTime, out int existingFrom))
                    continue;

                int existingTo = existingFrom + (int)Math.Round(c.DurationHours * 60);
                if (newFromMinutes < existingTo && newToMinutes > existingFrom)
                    return true;
            }

            return false;
        }

        // Accepts 12-hour ("10:00 AM") or 24-hour ("13:00") input.
        private static readonly string[] TimeFormats = { "h:mm tt", "hh:mm tt", "H:mm", "HH:mm" };

        private static bool TryParseTimeToMinutes(string? time, out int minutes)
        {
            minutes = 0;
            if (string.IsNullOrWhiteSpace(time)) return false;
            if (!DateTime.TryParseExact(time.Trim(), TimeFormats,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return false;
            minutes = dt.Hour * 60 + dt.Minute;
            return true;
        }

        private static string FormatMinutes(int totalMinutes)
        {
            int dayMinutes = 24 * 60;
            int normalized = ((totalMinutes % dayMinutes) + dayMinutes) % dayMinutes;
            return DateTime.Today.AddMinutes(normalized).ToString("hh:mm tt", CultureInfo.InvariantCulture);
        }

        private async Task<string> GenerateReferenceNoAsync(int storeId, int? branchId)
        {
            var query = _db.SaloonAppointmentHeaders.Where(h => h.StoreId == storeId);
            if (branchId.HasValue)
                query = query.Where(h => h.BranchId == branchId.Value);

            var lastRef = await query
                .Where(h => h.ReferenceNo != null)
                .OrderByDescending(h => h.Id)
                .Select(h => h.ReferenceNo)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastRef))
            {
                var numericPart = new string(lastRef.Where(char.IsDigit).ToArray());
                if (int.TryParse(numericPart, out int lastNumber))
                    nextNumber = lastNumber + 1;
            }

            return $"SAP{nextNumber:D2}";
        }
    }
}
