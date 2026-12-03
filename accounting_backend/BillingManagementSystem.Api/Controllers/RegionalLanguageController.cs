using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RegionalLanguageController : ControllerBase
    {
        private static readonly List<RegionalLanguageDto> Languages = new()
        {
            new RegionalLanguageDto { Code = "en", Name = "English", NativeName = "English" },
            new RegionalLanguageDto { Code = "hi", Name = "Hindi", NativeName = "हिन्दी" },
            new RegionalLanguageDto { Code = "ml", Name = "Malayalam", NativeName = "മലയാളം" },
            new RegionalLanguageDto { Code = "ta", Name = "Tamil", NativeName = "தமிழ்" },
            new RegionalLanguageDto { Code = "te", Name = "Telugu", NativeName = "తెలుగు" },
            new RegionalLanguageDto { Code = "kn", Name = "Kannada", NativeName = "ಕನ್ನಡ" },
            new RegionalLanguageDto { Code = "mr", Name = "Marathi", NativeName = "मराठी" },
            new RegionalLanguageDto { Code = "gu", Name = "Gujarati", NativeName = "ગુજરાતી" },
            new RegionalLanguageDto { Code = "bn", Name = "Bengali", NativeName = "বাংলা" },
            new RegionalLanguageDto { Code = "pa", Name = "Punjabi", NativeName = "ਪੰਜਾਬੀ" },
            new RegionalLanguageDto { Code = "or", Name = "Odia", NativeName = "ଓଡ଼ିଆ" },
            new RegionalLanguageDto { Code = "as", Name = "Assamese", NativeName = "অসমীয়া" },
            new RegionalLanguageDto { Code = "ur", Name = "Urdu", NativeName = "اردو" }
        };

        /// <summary>
        /// Get all available regional languages
        /// </summary>
        /// List of regional languages
        [HttpGet]
        public ActionResult<IEnumerable<RegionalLanguageDto>> GetAll()
        {
            return Ok(Languages);
        }
    }

    public class RegionalLanguageDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NativeName { get; set; } = string.Empty;
    }
}
