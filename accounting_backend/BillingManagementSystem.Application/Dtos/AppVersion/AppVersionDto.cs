namespace BillingManagementSystem.Application.Dtos.AppVersion
{
    /// <summary>
    /// Response for GET /api/AppVersion/check — used by Flutter app
    /// </summary>
    public class AppVersionCheckResponseDto
    {
        public bool ForceUpdate { get; set; }
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public string? UpdateMessage { get; set; }
    }

    /// <summary>
    /// Full admin view of an AppVersion record
    /// </summary>
    public class AppVersionDto
    {
        public int Id { get; set; }
        public string Platform { get; set; } = string.Empty;
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public bool ForceUpdate { get; set; }
        public string? UpdateMessage { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// Create a new platform version config
    /// </summary>
    public class CreateAppVersionDto
    {
        public string Platform { get; set; } = string.Empty;
        public string MinVersion { get; set; } = "1.0.0";
        public string LatestVersion { get; set; } = "1.0.0";
        public bool ForceUpdate { get; set; } = false;
        public string? UpdateMessage { get; set; }
    }

    /// <summary>
    /// Update an existing platform version config
    /// </summary>
    public class UpdateAppVersionDto
    {
        public string MinVersion { get; set; } = string.Empty;
        public string LatestVersion { get; set; } = string.Empty;
        public bool ForceUpdate { get; set; }
        public string? UpdateMessage { get; set; }
    }
}
