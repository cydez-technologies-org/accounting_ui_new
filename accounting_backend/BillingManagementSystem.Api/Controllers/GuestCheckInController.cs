using BillingManagementSystem.Application.Dtos.GuestCheckIn;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
    public class GuestCheckInController : ControllerBase
    {
        private readonly IGuestCheckInService _service;

        public GuestCheckInController(IGuestCheckInService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? status = null, [FromQuery] int? branchId = null, [FromQuery] string? search = null, [FromQuery] int? roomId = null)
        {
            CheckInStatus? statusEnum = null;
            if (!string.IsNullOrEmpty(status))
            {
                if (!Enum.TryParse<CheckInStatus>(status, true, out var parsed))
                    return BadRequest(new { Message = "Invalid status. Valid values: CheckedIn, CheckedOut, Cancelled" });
                statusEnum = parsed;
            }

            var result = await _service.GetAllAsync(page, pageSize, statusEnum, branchId, search, roomId);
            return Ok(result);
        }

        [HttpGet("by-room/{roomId}")]
        public async Task<IActionResult> GetByRoomId(int roomId)
        {
            var result = await _service.GetByRoomIdAsync(roomId);
            if (result == null) return NotFound(new { Message = "No active check-in found for this room" });
            return Ok(result);
        }

        [HttpPut("by-room/{roomId}")]
        public async Task<IActionResult> UpdateByRoomId(int roomId, [FromForm] UpdateGuestCheckInDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var checkIn = await _service.GetByRoomIdAsync(roomId);
            if (checkIn == null) return NotFound(new { Message = "No active check-in found for this room" });

            try
            {
                var result = await _service.UpdateAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("by-room/{roomId}/payment")]
        public async Task<IActionResult> AddPaymentByRoomId(int roomId, AddPaymentDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var checkIn = await _service.GetByRoomIdAsync(roomId);
            if (checkIn == null) return NotFound(new { Message = "No active check-in found for this room" });

            try
            {
                var result = await _service.AddPaymentAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("by-room/{roomId}/checkout")]
        public async Task<IActionResult> CheckoutByRoomId(int roomId, [FromBody] CheckoutDto? dto = null)
        {
            var checkIn = await _service.GetByRoomIdAsync(roomId);
            if (checkIn == null) return NotFound(new { Message = "No active check-in found for this room" });

            try
            {
                var result = await _service.CheckoutAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("by-room/{roomId}/cancel")]
        public async Task<IActionResult> CancelByRoomId(int roomId)
        {
            var checkIn = await _service.GetByRoomIdAsync(roomId);
            if (checkIn == null) return NotFound(new { Message = "No active check-in found for this room" });

            try
            {
                var result = await _service.CancelAsync(checkIn.Id);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpGet("by-checkinno/{checkinNo}")]
        public async Task<IActionResult> GetByCheckInNo(string checkinNo)
        {
            var result = await _service.GetByCheckInNoAsync(checkinNo);
            if (result == null) return NotFound(new { Message = "No check-in found with this check-in number" });
            return Ok(result);
        }

        [HttpPut("by-checkinno/{checkinNo}")]
        public async Task<IActionResult> UpdateByCheckInNo(string checkinNo, [FromForm] UpdateGuestCheckInDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var checkIn = await _service.GetByCheckInNoAsync(checkinNo);
            if (checkIn == null) return NotFound(new { Message = "No check-in found with this check-in number" });

            try
            {
                var result = await _service.UpdateAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("by-checkinno/{checkinNo}/payment")]
        public async Task<IActionResult> AddPaymentByCheckInNo(string checkinNo, AddPaymentDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var checkIn = await _service.GetByCheckInNoAsync(checkinNo);
            if (checkIn == null) return NotFound(new { Message = "No check-in found with this check-in number" });

            try
            {
                var result = await _service.AddPaymentAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("by-checkinno/{checkinNo}/checkout")]
        public async Task<IActionResult> CheckoutByCheckInNo(string checkinNo, [FromBody] CheckoutDto? dto = null)
        {
            var checkIn = await _service.GetByCheckInNoAsync(checkinNo);
            if (checkIn == null) return NotFound(new { Message = "No check-in found with this check-in number" });

            try
            {
                var result = await _service.CheckoutAsync(checkIn.Id, dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("by-checkinno/{checkinNo}/cancel")]
        public async Task<IActionResult> CancelByCheckInNo(string checkinNo)
        {
            var checkIn = await _service.GetByCheckInNoAsync(checkinNo);
            if (checkIn == null) return NotFound(new { Message = "No check-in found with this check-in number" });

            try
            {
                var result = await _service.CancelAsync(checkIn.Id);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _service.GetByIdAsync(id);
            if (result == null) return NotFound(new { Message = "Check-in not found" });
            return Ok(result);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromForm] CreateGuestCheckInDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _service.CreateAsync(dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("bulk")]
        public async Task<IActionResult> BulkCreate([FromForm] BulkCreateGuestCheckInDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _service.BulkCreateAsync(dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromForm] UpdateGuestCheckInDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _service.UpdateAsync(id, dto);
                if (result == null) return NotFound(new { Message = "Check-in not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("{id}/payment")]
        public async Task<IActionResult> AddPayment(int id, AddPaymentDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var result = await _service.AddPaymentAsync(id, dto);
                if (result == null) return NotFound(new { Message = "Check-in not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("{id}/checkout")]
        public async Task<IActionResult> Checkout(int id)
        {
            try
            {
                var result = await _service.CheckoutAsync(id);
                if (result == null) return NotFound(new { Message = "Check-in not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPatch("{id}/cancel")]
        public async Task<IActionResult> Cancel(int id)
        {
            try
            {
                var result = await _service.CancelAsync(id);
                if (result == null) return NotFound(new { Message = "Check-in not found" });
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpGet("generate-checkin-no")]
        public async Task<IActionResult> GenerateCheckInNo()
        {
            var checkInNo = await _service.GenerateCheckInNoAsync();
            return Ok(new { CheckInNo = checkInNo });
        }
    }
}
