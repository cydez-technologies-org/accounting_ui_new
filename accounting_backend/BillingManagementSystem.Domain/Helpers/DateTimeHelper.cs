namespace BillingManagementSystem.Domain.Helpers
{
    public static class DateTimeHelper
    {
        // IST = UTC+5:30 — hardcoded offset so it works on any server (Windows/Linux/Docker)
        private static readonly TimeSpan IstOffset = new TimeSpan(5, 30, 0);

        public static DateTime IndianNow => DateTime.UtcNow.Add(IstOffset);

        /// <summary>
        /// Gets the current date/time for a given country code.
        /// Falls back to IST if the country code is null or unknown.
        /// </summary>
        public static DateTime Now(string? countryCode)
        {
            var offset = GetOffsetForCountry(countryCode);
            return DateTime.UtcNow.Add(offset);
        }

        /// <summary>
        /// Converts a UTC DateTime to the timezone of the given country code.
        /// Unspecified/Local kinds are returned as-is.
        /// </summary>
        public static DateTime ToLocal(DateTime dt, string? countryCode)
        {
            if (dt.Kind != DateTimeKind.Utc) return dt;
            var offset = GetOffsetForCountry(countryCode);
            return dt.Add(offset);
        }

        /// <summary>
        /// Converts a UTC DateTime to IST. Unspecified/Local kinds are assumed IST already.
        /// </summary>
        public static DateTime ToIst(DateTime dt) =>
            dt.Kind == DateTimeKind.Utc ? dt.Add(IstOffset) : dt;

        /// <summary>
        /// Returns the UTC offset for a given ISO 3166-1 alpha-2 country code.
        /// </summary>
        public static TimeSpan GetOffsetForCountry(string? countryCode) =>
            (countryCode?.ToUpperInvariant()) switch
            {
                "IN" => new TimeSpan(5, 30, 0),   // IST  UTC+5:30
                "AE" => new TimeSpan(4, 0, 0),    // GST  UTC+4:00
                "OM" => new TimeSpan(4, 0, 0),    // GST  UTC+4:00
                "SA" => new TimeSpan(3, 0, 0),    // AST  UTC+3:00
                "QA" => new TimeSpan(3, 0, 0),    // AST  UTC+3:00
                "KW" => new TimeSpan(3, 0, 0),    // AST  UTC+3:00
                "BH" => new TimeSpan(3, 0, 0),    // AST  UTC+3:00
                "GB" => TimeSpan.Zero,             // GMT  UTC+0:00 (no DST handling)
                _    => new TimeSpan(5, 30, 0),    // Default to IST
            };

        // Keep this in case it's used elsewhere, but IndianNow now uses the offset directly
        private static readonly TimeZoneInfo IndianTimeZone = GetIndianTimeZone();

        private static TimeZoneInfo GetIndianTimeZone()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
                }
                catch
                {
                    return TimeZoneInfo.CreateCustomTimeZone("IST", IstOffset, "India Standard Time", "IST");
                }
            }
        }
    }
}
