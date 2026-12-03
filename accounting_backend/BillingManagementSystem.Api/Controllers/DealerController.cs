using BillingManagementSystem.Application.Dtos.Dealer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DealerController : ControllerBase
    {
        private readonly IDealerService _service;
        private readonly ApplicationDbContext _db;

        public DealerController(IDealerService service, ApplicationDbContext db)
        {
            _service = service;
            _db = db;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<DealerDto>>> GetAll()
        {
            try
            {
                var dealers = await _service.GetAllAsync();
                // Enrich with distributor names
                var distributorIds = dealers.Where(d => d.DistributorId.HasValue).Select(d => d.DistributorId!.Value).Distinct().ToList();
                var distributorNames = await _db.Distributors
                    .Where(d => distributorIds.Contains(d.Id))
                    .ToDictionaryAsync(d => d.Id, d => d.CompanyName);
                foreach (var dealer in dealers)
                    if (dealer.DistributorId.HasValue && distributorNames.TryGetValue(dealer.DistributorId.Value, out var name))
                        dealer.DistributorName = name;
                return Ok(dealers);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealers", error = ex.Message });
            }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<DealerDto>> GetById(int id)
        {
            try
            {
                var dealer = await _service.GetByIdAsync(id);
                if (dealer == null)
                    return NotFound(new { message = $"Dealer with ID {id} not found" });

                return Ok(dealer);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealer", error = ex.Message });
            }
        }

        [HttpGet("distributor/{distributorId}")]
        public async Task<ActionResult<IEnumerable<DealerDto>>> GetByDistributorId(int distributorId)
        {
            try
            {
                var dealers = await _service.GetByDistributorIdAsync(distributorId);
                return Ok(dealers);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealers", error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<ActionResult<DealerDto>> Create([FromBody] CreateDealerDto dto)
        {
            try
            {
                Console.WriteLine($"📝 Dealer creation request received");
                Console.WriteLine($"📝 User: {User.Identity?.Name}, IsAuthenticated: {User.Identity?.IsAuthenticated}");
                Console.WriteLine($"📝 Role: {User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value}");
                Console.WriteLine($"📝 DTO: {dto.DealerCompanyName}, {dto.Email}");
                
                var created = await _service.CreateAsync(dto);
                Console.WriteLine($"✅ Dealer created successfully: ID={created.Id}");
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"❌ InvalidOperationException: {ex.Message}");
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Exception creating dealer: {ex.Message}");
                Console.WriteLine($"❌ StackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Error creating dealer", error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<DealerDto>> Update(int id, [FromBody] UpdateDealerDto dto)
        {
            try
            {
                Console.WriteLine($"📝 Dealer update request received for ID: {id}");
                Console.WriteLine($"📝 User: {User.Identity?.Name}, IsAuthenticated: {User.Identity?.IsAuthenticated}");
                Console.WriteLine($"📝 DTO: {dto.DealerCompanyName}, {dto.Email}");
                
                var updated = await _service.UpdateAsync(id, dto);
                Console.WriteLine($"✅ Dealer updated successfully: ID={id}");
                return Ok(updated);
            }
            catch (KeyNotFoundException ex)
            {
                Console.WriteLine($"❌ Dealer not found: {ex.Message}");
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Exception updating dealer: {ex.Message}");
                Console.WriteLine($"❌ StackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Error updating dealer", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                Console.WriteLine($"📝 Dealer delete request received for ID: {id}");
                Console.WriteLine($"📝 User: {User.Identity?.Name}, IsAuthenticated: {User.Identity?.IsAuthenticated}");
                
                await _service.DeleteAsync(id);
                Console.WriteLine($"✅ Dealer deleted successfully: ID={id}");
                return Ok(new { success = true, message = "Dealer deleted successfully" });
            }
            catch (KeyNotFoundException ex)
            {
                Console.WriteLine($"❌ Dealer not found: {ex.Message}");
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Exception deleting dealer: {ex.Message}");
                Console.WriteLine($"❌ StackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Error deleting dealer", error = ex.Message });
            }
        }
    }
}
