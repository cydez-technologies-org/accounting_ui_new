using BillingManagementSystem.Application.Dtos.AppVersion;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AppVersionController : ControllerBase
    {
        private readonly IAppVersionService _service;

        public AppVersionController(IAppVersionService service)
        {
            _service = service;
        }

        /// <summary>
        /// Check if the Flutter app needs an update.
        /// Called by app on startup — no auth required.
        /// GET /api/AppVersion/check?platform=android&currentVersion=1.0.0
        /// </summary>
        [AllowAnonymous]
        [HttpGet("check")]
        public async Task<IActionResult> CheckVersion([FromQuery] string platform, [FromQuery] string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(platform) || string.IsNullOrWhiteSpace(currentVersion))
                return BadRequest(new { Message = "platform and currentVersion are required." });

            var result = await _service.CheckVersionAsync(platform, currentVersion);

            if (result == null)
                return Ok(new AppVersionCheckResponseDto
                {
                    ForceUpdate = false,
                    MinVersion = currentVersion,
                    LatestVersion = currentVersion
                });

            return Ok(result);
        }

        /// <summary>
        /// Get all platform version configs (admin)
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _service.GetAllAsync();
            return Ok(result);
        }

        /// <summary>
        /// Get version config by platform (admin)
        /// </summary>
        [Authorize(Roles = "SuperAdmin,Administrator")]
        [HttpGet("{platform}")]
        public async Task<IActionResult> GetByPlatform(string platform)
        {
            var result = await _service.GetByPlatformAsync(platform);
            if (result == null) return NotFound(new { Message = $"No version config found for platform '{platform}'." });
            return Ok(result);
        }

        /// <summary>
        /// Create a new platform version config (admin)
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateAppVersionDto dto)
        {
            try
            {
                var result = await _service.CreateAsync(dto);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Update an existing platform version config (admin)
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateAppVersionDto dto)
        {
            var result = await _service.UpdateAsync(id, dto);
            if (!result) return NotFound(new { Message = "Version config not found." });
            return Ok(new { Message = "Version config updated successfully." });
        }
    }
}
