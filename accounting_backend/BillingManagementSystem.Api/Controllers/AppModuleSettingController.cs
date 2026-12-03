using BillingManagementSystem.Application.Dtos.AppModuleSetting;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AppModuleSettingController : ControllerBase
    {
        private readonly IAppModuleSettingService _service;

        public AppModuleSettingController(IAppModuleSettingService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<AppModuleSettingDto>> Get()
        {
            var result = await _service.GetAsync();
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<AppModuleSettingDto>> Save([FromBody] AppModuleSettingDto dto)
        {
            var result = await _service.SaveAsync(dto);
            return Ok(result);
        }
    }
}
