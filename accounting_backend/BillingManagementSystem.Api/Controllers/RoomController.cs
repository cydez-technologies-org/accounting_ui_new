using BillingManagementSystem.Application.Dtos.Room;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
    public class RoomController : ControllerBase
    {
        private readonly IRoomService _roomService;

        public RoomController(IRoomService roomService)
        {
            _roomService = roomService;
        }

        // ─── Room Types ───────────────────────────────────────────

        [HttpGet("types")]
        public async Task<IActionResult> GetRoomTypes()
        {
            var result = await _roomService.GetAllRoomTypesAsync();
            return Ok(result);
        }

        [HttpGet("types/{id}")]
        public async Task<IActionResult> GetRoomType(int id)
        {
            var result = await _roomService.GetRoomTypeByIdAsync(id);
            if (result == null) return NotFound(new { Message = "Room type not found" });
            return Ok(result);
        }

        [HttpPost("types")]
        public async Task<IActionResult> CreateRoomType(CreateRoomTypeDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.CreateRoomTypeAsync(dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("types/{id}")]
        public async Task<IActionResult> UpdateRoomType(int id, UpdateRoomTypeDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.UpdateRoomTypeAsync(id, dto);
                if (result == null) return NotFound(new { Message = "Room type not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("types/{id}")]
        public async Task<IActionResult> DeleteRoomType(int id)
        {
            var result = await _roomService.DeleteRoomTypeAsync(id);
            if (!result) return NotFound(new { Message = "Room type not found" });
            return Ok(new { Message = "Room type deleted successfully" });
        }

        // ─── Rooms ────────────────────────────────────────────────

        [HttpGet("floors")]
        public async Task<IActionResult> GetFloors([FromQuery] int? branchId)
        {
            var floors = await _roomService.GetFloorsAsync(branchId);
            return Ok(floors);
        }

        [HttpGet]
        public async Task<IActionResult> GetRooms([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] int? branchId = null, [FromQuery] string? status = null, [FromQuery] int? roomTypeId = null, [FromQuery] string? floor = null, [FromQuery] string? search = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            RoomStatus? statusEnum = null;
            if (!string.IsNullOrEmpty(status))
            {
                if (!Enum.TryParse<RoomStatus>(status, true, out var parsed))
                    return BadRequest(new { Message = "Invalid status. Valid values: Available, Occupied, Maintenance, CheckoutPending" });
                statusEnum = parsed;
            }

            if ((fromDate.HasValue && !toDate.HasValue) || (!fromDate.HasValue && toDate.HasValue))
                return BadRequest(new { Message = "Both fromDate and toDate are required for availability check" });

            if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                return BadRequest(new { Message = "fromDate must be before or equal to toDate" });

            var result = await _roomService.GetAllRoomsAsync(page, pageSize, branchId, statusEnum, roomTypeId, floor, search, fromDate, toDate);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetRoom(int id)
        {
            var result = await _roomService.GetRoomByIdAsync(id);
            if (result == null) return NotFound(new { Message = "Room not found" });
            return Ok(result);
        }

        [HttpPost]
        public async Task<IActionResult> CreateRoom(CreateRoomDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.CreateRoomAsync(dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("bulk")]
        public async Task<IActionResult> BulkCreateRooms(BulkCreateRoomDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.BulkCreateRoomsAsync(dto);
                return Ok(new { Message = $"{result.Count()} rooms created successfully", Rooms = result });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateRoom(int id, UpdateRoomDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.UpdateRoomAsync(id, dto);
                if (result == null) return NotFound(new { Message = "Room not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateRoomStatus(int id, UpdateRoomStatusDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _roomService.UpdateRoomStatusAsync(id, dto);
                if (result == null) return NotFound(new { Message = "Room not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRoom(int id)
        {
            var result = await _roomService.DeleteRoomAsync(id);
            if (!result) return NotFound(new { Message = "Room not found" });
            return Ok(new { Message = "Room deleted successfully" });
        }
    }
}
