using BillingManagementSystem.Application.Dtos.AccountGroup;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AccountGroupController : ControllerBase
    {
        private readonly IAccountGroupService _service;

        public AccountGroupController(IAccountGroupService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<AccountGroupDto>>> GetAll()
        {
            var accountGroups = await _service.GetAllAsync();
            return Ok(accountGroups);
        }

        [HttpGet("base-groups")]
        public ActionResult<IEnumerable<object>> GetBaseGroups()
        {
            var baseGroups = new[]
            {
                new { Id = 1, Name = "Capital Account" },
                new { Id = 2, Name = "Current Asset" },
                new { Id = 3, Name = "Current Liability" },
                new { Id = 4, Name = "Direct Expense" },
                new { Id = 5, Name = "Direct Income" },
                new { Id = 6, Name = "Fixed Asset" },
                new { Id = 7, Name = "InDirect Expense" },
                new { Id = 8, Name = "InDirect Income" },
                new { Id = 9, Name = "LongTerm Liability" }
            };
            return Ok(baseGroups);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<AccountGroupDto>> GetById(int id)
        {
            var accountGroup = await _service.GetByIdAsync(id);
            if (accountGroup == null) return NotFound();
            return Ok(accountGroup);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateAccountGroupDto dto)
        {
            try
            {
                var created = await _service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateAccountGroupDto dto)
        {
            try
            {
                var updated = await _service.UpdateAsync(id, dto);
                if (!updated) return NotFound();
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await _service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
    }
}
