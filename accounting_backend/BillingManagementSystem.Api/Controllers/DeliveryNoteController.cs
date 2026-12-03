using BillingManagementSystem.Application.Dtos.DeliveryNote;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DeliveryNoteController : ControllerBase
    {
        private readonly DeliveryNoteService _service;
        public DeliveryNoteController(DeliveryNoteService service)
        {
            _service = service;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDeliveryNoteDto dto)
        {
            var note = await _service.CreateAsync(dto);
            return Ok(note);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var notes = await _service.GetAllAsync();
            return Ok(notes);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var note = await _service.GetByIdAsync(id);
            if (note == null)
                return NotFound();
            return Ok(note);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateDeliveryNoteDto dto)
        {
            var result = await _service.UpdateAsync(id, dto);
            if (!result)
                return NotFound();
            var note = await _service.GetByIdAsync(id);
            return Ok(new { message = "Delivery note updated successfully", DeliveryNoteID = note?.DeliveryNoteID ?? "" });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var note = await _service.GetByIdAsync(id);
            var result = await _service.DeleteAsync(id);
            if (!result)
                return NotFound();
            return Ok(new { message = "Delivery note deleted successfully", DeliveryNoteID = note?.DeliveryNoteID ?? "" });
        }
    }
}