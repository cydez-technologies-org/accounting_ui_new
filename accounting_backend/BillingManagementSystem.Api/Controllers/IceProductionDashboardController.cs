using BillingManagementSystem.Application.Dtos.IceRack;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [Tags("Ice Production Management")]
    public class IceProductionDashboardController : ControllerBase
    {
        private readonly IIceRackService _service;

        public IceProductionDashboardController(IIceRackService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<List<IceProductionDashboardDto>>> Get([FromQuery] int? branchId)
        {
            var result = await _service.GetDashboardAsync(branchId);
            return Ok(result);
        }
    }
}
