using BillingManagementSystem.Application.Dtos.HomeModuleSetting;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class HomeModuleSettingController : ControllerBase
    {
        private readonly IHomeModuleSettingService _service;

        public HomeModuleSettingController(IHomeModuleSettingService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<HomeModuleSettingDto>> Get()
        {
            var result = await _service.GetAsync();
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<HomeModuleSettingDto>> Save([FromBody] HomeModuleSettingDto dto)
        {
            var result = await _service.SaveAsync(dto);
            return Ok(result);
        }
    }
}
