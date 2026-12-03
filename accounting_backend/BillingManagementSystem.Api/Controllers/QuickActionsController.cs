using BillingManagementSystem.Application.Dtos.QuickAction;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class QuickActionsController : ControllerBase
    {
        private readonly IQuickActionSettingService _service;

        public QuickActionsController(IQuickActionSettingService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<QuickActionSettingDto>> Get()
        {
            var result = await _service.GetAsync();
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<QuickActionSettingDto>> Save([FromBody] QuickActionSettingDto dto)
        {
            var result = await _service.SaveAsync(dto);
            return Ok(result);
        }
    }
}
