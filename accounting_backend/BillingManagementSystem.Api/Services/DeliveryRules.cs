using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Delivery rules (DeliveryArea rows): where a branch delivers (radius, states, all India),
    /// how (local delivery or courier) and how long it takes (a range in minutes, hours or days).
    /// Shared by the admin endpoints and the public ones.
    /// </summary>
    public static class DeliveryRules
    {
        /// <summary>States and union territories of India, as stored in DeliveryArea.States.</summary>
        public static readonly string[] IndianStates =
        {
            "Andhra Pradesh", "Arunachal Pradesh", "Assam", "Bihar", "Chhattisgarh", "Goa", "Gujarat",
            "Haryana", "Himachal Pradesh", "Jharkhand", "Karnataka", "Kerala", "Madhya Pradesh",
            "Maharashtra", "Manipur", "Meghalaya", "Mizoram", "Nagaland", "Odisha", "Punjab",
            "Rajasthan", "Sikkim", "Tamil Nadu", "Telangana", "Tripura", "Uttar Pradesh",
            "Uttarakhand", "West Bengal",
            "Andaman and Nicobar Islands", "Chandigarh", "Dadra and Nagar Haveli and Daman and Diu",
            "Delhi", "Jammu and Kashmir", "Ladakh", "Lakshadweep", "Puducherry",
        };

        private static readonly Dictionary<string, string> StateByLowerName =
            IndianStates.ToDictionary(s => s.ToLowerInvariant(), s => s);

        /// <summary>Largest allowed delivery time per unit.</summary>
        private static int MaxFor(string unit) => unit switch
        {
            DeliveryTimeUnits.Minutes => 1440,
            DeliveryTimeUnits.Hours => 168,
            _ => 60, // Days
        };

        /// <summary>The rule fields after validation, ready to store.</summary>
        public sealed record Normalized(
            string CoverageType,
            string? States,
            string DeliveryMethod,
            int DeliveryTimeMin,
            int? DeliveryTimeMax,
            string DeliveryTimeUnit,
            int EstimatedDeliveryMinutes,
            string DeliveryTypes);

        /// <summary>
        /// Validates and normalizes the rule fields of a create/update request.
        /// Fields an older client leaves out fall back to <paramref name="existing"/> (on update)
        /// or to the previous defaults (radius, local delivery, EstimatedDeliveryMinutes).
        /// Returns an error message, or null and the normalized values.
        /// </summary>
        public static (string? Error, Normalized? Value) Normalize(
            string? coverageType,
            List<string>? states,
            string? deliveryMethod,
            int? timeMin,
            int? timeMax,
            string? timeUnit,
            int estimatedDeliveryMinutes,
            List<string> legacyDeliveryTypes,
            DeliveryArea? existing = null)
        {
            // Coverage
            var coverage = Pick(coverageType, DeliveryCoverageTypes.All) ?? existing?.CoverageType ?? DeliveryCoverageTypes.Radius;
            if (coverageType != null && Pick(coverageType, DeliveryCoverageTypes.All) == null)
                return ("Coverage type must be Radius, State or India.", null);

            string? statesValue = null;
            if (coverage == DeliveryCoverageTypes.State)
            {
                var source = states ?? SplitStates(existing?.States);
                var normalized = new List<string>();
                foreach (var raw in source)
                {
                    var name = raw?.Trim() ?? string.Empty;
                    if (name.Length == 0) continue;
                    if (!StateByLowerName.TryGetValue(name.ToLowerInvariant(), out var canonical))
                        return ($"Unknown state: {name}.", null);
                    if (!normalized.Contains(canonical)) normalized.Add(canonical);
                }
                if (normalized.Count == 0)
                    return ("Choose at least one state.", null);
                statesValue = string.Join(",", normalized);
            }

            // Method
            var method = Pick(deliveryMethod, DeliveryMethods.All) ?? existing?.DeliveryMethod ?? DeliveryMethods.LocalDelivery;
            if (deliveryMethod != null && Pick(deliveryMethod, DeliveryMethods.All) == null)
                return ("Delivery method must be LocalDelivery or Courier.", null);

            // Time: new range if sent; otherwise keep the existing range, else use EstimatedDeliveryMinutes.
            string unit;
            int min;
            int? max;
            if (timeMin != null || timeMax != null || timeUnit != null)
            {
                unit = Pick(timeUnit, DeliveryTimeUnits.All) ?? DeliveryTimeUnits.Minutes;
                if (timeUnit != null && Pick(timeUnit, DeliveryTimeUnits.All) == null)
                    return ("Delivery time unit must be Minutes, Hours or Days.", null);
                if (timeMin == null)
                    return ("Enter the delivery time.", null);
                min = timeMin.Value;
                max = timeMax;
            }
            else if (existing?.DeliveryTimeMin != null && estimatedDeliveryMinutes == existing.EstimatedDeliveryMinutes)
            {
                unit = existing.DeliveryTimeUnit;
                min = existing.DeliveryTimeMin.Value;
                max = existing.DeliveryTimeMax;
            }
            else
            {
                unit = DeliveryTimeUnits.Minutes;
                min = estimatedDeliveryMinutes;
                max = null;
            }

            var limit = MaxFor(unit);
            if (min < 1 || min > limit)
                return ($"Delivery time must be between 1 and {limit} {unit.ToLowerInvariant()}.", null);
            if (max != null && (max < min || max > limit))
                return ($"The 'to' time must be between {min} and {limit} {unit.ToLowerInvariant()}.", null);
            if (max == min) max = null;

            return (null, new Normalized(
                coverage,
                statesValue,
                method,
                min,
                max,
                unit,
                ToMinutes(max ?? min, unit),
                LegacyDeliveryTypes(method, legacyDeliveryTypes, deliveryMethod != null)));
        }

        /// <summary>"30–45 minutes", "1 hour", "2–3 days". Falls back to EstimatedDeliveryMinutes for older rows.</summary>
        public static string TimeText(DeliveryArea area) =>
            area.DeliveryTimeMin is int min
                ? TimeText(min, area.DeliveryTimeMax, area.DeliveryTimeUnit)
                : TimeText(area.EstimatedDeliveryMinutes, null, DeliveryTimeUnits.Minutes);

        public static string TimeText(int min, int? max, string unit)
        {
            var upper = max ?? min;
            var word = unit switch
            {
                DeliveryTimeUnits.Hours => upper == 1 ? "hour" : "hours",
                DeliveryTimeUnits.Days => upper == 1 ? "day" : "days",
                _ => upper == 1 ? "minute" : "minutes",
            };
            return max != null && max != min ? $"{min}–{max} {word}" : $"{min} {word}";
        }

        /// <summary>
        /// Whether a rule delivers to an address: India always; State when the address's state is listed;
        /// Radius when the address has a location inside the circle (no location: not covered).
        /// </summary>
        public static bool Covers(DeliveryArea area, string? state, double? lat, double? lng)
        {
            switch (area.CoverageType)
            {
                case DeliveryCoverageTypes.India:
                    return true;
                case DeliveryCoverageTypes.State:
                    var s = state?.Trim();
                    return !string.IsNullOrEmpty(s)
                        && SplitStates(area.States).Any(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase));
                default:
                    return lat.HasValue && lng.HasValue && area.Latitude.HasValue && area.Longitude.HasValue
                        && DistanceKm(lat.Value, lng.Value, area.Latitude.Value, area.Longitude.Value) <= area.RadiusKm;
            }
        }

        /// <summary>Great-circle distance in km (Haversine).</summary>
        public static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
        {
            static double Rad(double d) => d * Math.PI / 180.0;
            var dLat = Rad(lat2 - lat1);
            var dLng = Rad(lng2 - lng1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                  + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
            return 6371.0 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        /// <summary>"Ready in 2 hours" / "Ready in 45 minutes"; null when the shop set no time.</summary>
        public static string? PickupReadyText(int? minutes)
        {
            if (minutes is not int m || m <= 0) return null;
            var text = m >= 60 && m % 60 == 0
                ? TimeText(m / 60, null, DeliveryTimeUnits.Hours)
                : TimeText(m, null, DeliveryTimeUnits.Minutes);
            return "Ready in " + text;
        }

        public static List<string> SplitStates(string? states) =>
            string.IsNullOrWhiteSpace(states)
                ? new List<string>()
                : states.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        public static DeliveryAreaDto ToDto(DeliveryArea a) => new()
        {
            Id = a.Id,
            StoreId = a.StoreId,
            BranchId = a.BranchId,
            CustomerAreaId = a.CustomerAreaId,
            AreaName = a.AreaName,
            DeliveryCharge = a.DeliveryCharge,
            HandlingFee = a.HandlingFee,
            EstimatedDeliveryMinutes = a.EstimatedDeliveryMinutes,
            MinimumOrderAmount = a.MinimumOrderAmount,
            IsActive = a.IsActive,
            Latitude = a.Latitude,
            Longitude = a.Longitude,
            RadiusKm = a.RadiusKm,
            DeliveryTypes = a.DeliveryTypes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            CoverageType = a.CoverageType,
            States = SplitStates(a.States),
            DeliveryMethod = a.DeliveryMethod,
            DeliveryTimeMin = a.DeliveryTimeMin,
            DeliveryTimeMax = a.DeliveryTimeMax,
            DeliveryTimeUnit = a.DeliveryTimeUnit,
            DeliveryTimeText = TimeText(a),
        };

        private static int ToMinutes(int value, string unit) => unit switch
        {
            DeliveryTimeUnits.Hours => value * 60,
            DeliveryTimeUnits.Days => value * 1440,
            _ => value,
        };

        /// <summary>
        /// Keeps the older DeliveryTypes label in step for clients that still read it:
        /// Courier → "Courier", LocalDelivery → "SpotDelivery". Older clients that don't send
        /// DeliveryMethod keep their own DeliveryTypes list.
        /// </summary>
        private static string LegacyDeliveryTypes(string method, List<string> legacy, bool methodSent)
        {
            if (!methodSent) return string.Join(",", legacy);
            return method == DeliveryMethods.Courier ? "Courier" : "SpotDelivery";
        }

        private static string? Pick(string? value, string[] allowed) =>
            value == null ? null : allowed.FirstOrDefault(a => string.Equals(a, value.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
