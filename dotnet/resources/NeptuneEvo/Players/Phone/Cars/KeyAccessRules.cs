using System;
using System.Globalization;

namespace NeptuneEvo.Players.Phone.Cars
{
    // Current physical key payload: exact personal vehicle SQL ID and lock generation.
    // Reject malformed, alternate formatting and stale tokens before resolving a vehicle.
    public static class KeyAccessRules
    {
        public static bool TryIdentity(string token, out int vehicleId, out int generation)
        {
            vehicleId = generation = 0;
            if (string.IsNullOrEmpty(token) || token.Length > 21) return false;
            var parts = token.Split('_');
            return parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out vehicleId) &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out generation) &&
                vehicleId > 0 && generation >= 0 &&
                token == vehicleId.ToString(CultureInfo.InvariantCulture) + "_" + generation.ToString(CultureInfo.InvariantCulture);
        }

        public static bool Matches(string token, int vehicleId, int generation)
        {
            return TryIdentity(token, out var id, out var revision) && id == vehicleId && revision == generation;
        }
    }
}
