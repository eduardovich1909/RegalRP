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
        // Original server tariff, including Convert.ToInt32 midpoint-to-even.
        // The phone renewal and existing hourly price callers use this too.
        public static int Price(int vip, int level, int amount)
        {
            switch (vip)
            {
                case 1: amount = Convert.ToInt32(amount * 0.9); break;
                case 2: amount = Convert.ToInt32(amount * 0.85); break;
                case 3: amount = Convert.ToInt32(amount * 0.8); break;
                case 4:
                case 5: amount = Convert.ToInt32(amount * 0.75); break;
            }
            return PriceToLevel(level, amount);
        }

        public static int PriceToLevel(int level, int amount)
        {
            if (level <= 2) return Convert.ToInt32(amount * 1.0);
            if (level <= 4) return Convert.ToInt32(amount * 1.5);
            if (level <= 6) return Convert.ToInt32(amount * 2.0);
            if (level <= 9) return Convert.ToInt32(amount * 4.5);
            if (level <= 19) return Convert.ToInt32(amount * 6.0);
            return Convert.ToInt32(amount * 8.0);
        }

        public static bool TryBuildQuotes(int hourly, bool job, int vip, int level, out int[] quotes)
        {
            quotes = null;
            var table = new int[job ? 1 : 8];
            for (int hour = 1; hour <= table.Length; hour++)
            {
                if (!TryBasePrice(hourly, hour, job, 0, 1, true, out int basePrice)) return false;
                table[hour - 1] = Price(vip, level, basePrice);
            }
            quotes = table;
            return true;
        }
    }
}
