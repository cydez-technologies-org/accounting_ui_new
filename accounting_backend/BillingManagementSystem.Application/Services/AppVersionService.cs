using BillingManagementSystem.Application.Dtos.AppVersion;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class AppVersionService : IAppVersionService
    {
        private readonly ApplicationDbContext _context;

        public AppVersionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<AppVersionCheckResponseDto?> CheckVersionAsync(string platform, string currentVersion)
        {
            var record = await _context.AppVersions
                .FirstOrDefaultAsync(v => v.Platform.ToLower() == platform.ToLower());

            if (record == null)
                return null;

            // Determine if force update is needed:
            // Either explicitly forced OR current version is below minimum
            var forceUpdate = record.ForceUpdate || IsVersionBelow(currentVersion, record.MinVersion);

            return new AppVersionCheckResponseDto
            {
                ForceUpdate = forceUpdate,
                MinVersion = record.MinVersion,
                LatestVersion = record.LatestVersion,
                UpdateMessage = record.UpdateMessage
            };
        }

        public async Task<IEnumerable<AppVersionDto>> GetAllAsync()
        {
            return await _context.AppVersions
                .OrderBy(v => v.Platform)
                .Select(v => new AppVersionDto
                {
                    Id = v.Id,
                    Platform = v.Platform,
                    MinVersion = v.MinVersion,
                    LatestVersion = v.LatestVersion,
                    ForceUpdate = v.ForceUpdate,
                    UpdateMessage = v.UpdateMessage,
                    UpdatedAt = v.UpdatedAt
                })
                .ToListAsync();
        }

        public async Task<AppVersionDto?> GetByPlatformAsync(string platform)
        {
            var record = await _context.AppVersions
                .FirstOrDefaultAsync(v => v.Platform.ToLower() == platform.ToLower());

            if (record == null) return null;

            return new AppVersionDto
            {
                Id = record.Id,
                Platform = record.Platform,
                MinVersion = record.MinVersion,
                LatestVersion = record.LatestVersion,
                ForceUpdate = record.ForceUpdate,
                UpdateMessage = record.UpdateMessage,
                UpdatedAt = record.UpdatedAt
            };
        }

        public async Task<AppVersionDto> CreateAsync(CreateAppVersionDto dto)
        {
            // Check if platform already exists
            var existing = await _context.AppVersions
                .FirstOrDefaultAsync(v => v.Platform.ToLower() == dto.Platform.ToLower());

            if (existing != null)
                throw new InvalidOperationException($"Version config for platform '{dto.Platform}' already exists. Use update instead.");

            var entity = new Domain.Models.AppVersion
            {
                Platform = dto.Platform.ToLower(),
                MinVersion = dto.MinVersion,
                LatestVersion = dto.LatestVersion,
                ForceUpdate = dto.ForceUpdate,
                UpdateMessage = dto.UpdateMessage,
                UpdatedAt = DateTimeHelper.IndianNow
            };

            _context.AppVersions.Add(entity);
            await _context.SaveChangesAsync();

            return new AppVersionDto
            {
                Id = entity.Id,
                Platform = entity.Platform,
                MinVersion = entity.MinVersion,
                LatestVersion = entity.LatestVersion,
                ForceUpdate = entity.ForceUpdate,
                UpdateMessage = entity.UpdateMessage,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateAppVersionDto dto)
        {
            var entity = await _context.AppVersions.FindAsync(id);
            if (entity == null) return false;

            entity.MinVersion = dto.MinVersion;
            entity.LatestVersion = dto.LatestVersion;
            entity.ForceUpdate = dto.ForceUpdate;
            entity.UpdateMessage = dto.UpdateMessage;
            entity.UpdatedAt = DateTimeHelper.IndianNow;

            await _context.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// Compare two semver strings. Returns true if current is below minimum.
        /// </summary>
        private static bool IsVersionBelow(string currentVersion, string minVersion)
        {
            try
            {
                var current = Version.Parse(NormalizeVersion(currentVersion));
                var minimum = Version.Parse(NormalizeVersion(minVersion));
                return current < minimum;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Normalize version string to ensure it has at least 3 parts (e.g. "1.0" → "1.0.0")
        /// </summary>
        private static string NormalizeVersion(string version)
        {
            var parts = version.Split('.');
            while (parts.Length < 3)
            {
                version += ".0";
                parts = version.Split('.');
            }
            return version;
        }
    }
}
