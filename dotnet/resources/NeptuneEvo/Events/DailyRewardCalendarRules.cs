using System;
using System.Collections.Generic;
using System.Globalization;

namespace NeptuneEvo.Events
{
    // Pure UI projection and claim bounds. The configured reward itself remains server-only until receipt.
    public static class DailyRewardCalendarRules
    {
        public const int WeeklySlot = 7;
        public const int MaximumSnapshotLifetimeMs = 90000;

        public static string DateKey(DateTime now) => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static int SnapshotLifetimeMs(DateTime now) => (int)Math.Max(0, Math.Min(MaximumSnapshotLifetimeMs, (now.Date.AddDays(1) - now).TotalMilliseconds));
        public static bool ScopeMatches(int currentActor, int currentWeek, DateTime now, int actor, int week, string date)
            => currentActor > 0 && currentActor == actor && currentWeek == week && String.Equals(DateKey(now), date, StringComparison.Ordinal);

        public static bool IsCalendarSlot(int slot) => slot >= 0 && slot <= WeeklySlot;

        public static int Remaining(int slot, int dailyMinutes, int weeklyMinutes, int dailyRequired, int weeklyRequired)
            => Math.Max(0, slot == WeeklySlot ? weeklyRequired - Math.Max(0, weeklyMinutes) : dailyRequired - Math.Max(0, dailyMinutes));

        // 0 pending, 1 received, 2 claimable, 3 skipped, 4 still earning.
        public static int Status(int slot, int todaySlot, bool received, int dailyMinutes, int weeklyMinutes, int dailyRequired, int weeklyRequired)
        {
            if (!IsCalendarSlot(slot) || todaySlot < 0 || todaySlot >= WeeklySlot) return 0;
            if (received) return 1;
            if (slot == todaySlot || slot == WeeklySlot)
                return Remaining(slot, dailyMinutes, weeklyMinutes, dailyRequired, weeklyRequired) == 0 ? 2 : 4;
            return slot < todaySlot ? 3 : 0;
        }

        public static bool CanClaim(int slot, int todaySlot, bool received, int dailyMinutes, int weeklyMinutes, int dailyRequired, int weeklyRequired)
            => Status(slot, todaySlot, received, dailyMinutes, weeklyMinutes, dailyRequired, weeklyRequired) == 2;

        public static string DateForSlot(DateTime today, int todaySlot, int slot)
            => slot >= 0 && slot < WeeklySlot && todaySlot >= 0 && todaySlot < WeeklySlot
                ? today.Date.AddDays(slot - todaySlot).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : null;

        // Keep positional wire shape for compatibility (older clients ignore appended values).
        // Even a ready gift is concealed until it was actually received, never only in CSS/CEF.
        public static List<object> Project(int slot, int status, int remaining, string date, int? required,
            string description, int type, int itemId, string data, string image)
        {
            bool reveal = status == 1;
            return new List<object> {
                slot, reveal ? description : null, reveal ? (int?)type : null,
                reveal ? (int?)itemId : null, reveal ? data : null, reveal ? image : null,
                status, status == 4 ? (int?)Math.Max(0, remaining) : null, date, required
            };
        }
    }
}
