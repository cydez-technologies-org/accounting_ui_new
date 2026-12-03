using BillingManagementSystem.Application.Dtos.AppVersion;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IAppVersionService
    {
        /// <summary>
        /// Check version for a platform — called by Flutter app
        /// </summary>
        Task<AppVersionCheckResponseDto?> CheckVersionAsync(string platform, string currentVersion);

        /// <summary>
        /// Get all platform version configs (admin)
        /// </summary>
        Task<IEnumerable<AppVersionDto>> GetAllAsync();

        /// <summary>
        /// Get version config by platform (admin)
        /// </summary>
        Task<AppVersionDto?> GetByPlatformAsync(string platform);

        /// <summary>
        /// Create a new platform version config (admin)
        /// </summary>
        Task<AppVersionDto> CreateAsync(CreateAppVersionDto dto);

        /// <summary>
        /// Update an existing platform version config (admin)
        /// </summary>
        Task<bool> UpdateAsync(int id, UpdateAppVersionDto dto);
    }
}
