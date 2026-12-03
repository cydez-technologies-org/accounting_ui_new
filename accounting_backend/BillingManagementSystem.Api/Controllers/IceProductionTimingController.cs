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
    public class IceProductionTimingController : ControllerBase
    {
        private readonly IIceProductionTimingService _service;

        public IceProductionTimingController(IIceProductionTimingService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<IceProductionTimingDto>> Get([FromQuery] int? branchId)
        {
            var result = await _service.GetAsync(branchId);
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<IceProductionTimingDto>> Save([FromBody] IceProductionTimingDto dto)
        {
            var result = await _service.SaveAsync(dto);
            return Ok(result);
        }
    }
}
