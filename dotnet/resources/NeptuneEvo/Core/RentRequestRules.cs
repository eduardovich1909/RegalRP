using System;

namespace NeptuneEvo.Core
{
    // Match the existing rental UI contract: civilian 1–8 hours, job 1 hour,
    // a configured palette index and the current site's catalogue only.
    public static class RentRequestRules
    {
        public static bool TryBasePrice(int hourly, int hours, bool job, int color,
            int paletteCount, bool offered, out int basePrice)
        {
            basePrice = 0;
            if (!offered || hourly < 0 || hours < 1 || hours > 8 ||
                (job && hours != 1) || color < 0 || color >= paletteCount) return false;
            long total = (long)hourly * hours;
            // Existing level tariff reaches 8x. Bound before multiplication,
            // including the configured zero-price mower.
            if (total > int.MaxValue / 8) return false;
            basePrice = (int)total;
            return true;
        }
    }
}
