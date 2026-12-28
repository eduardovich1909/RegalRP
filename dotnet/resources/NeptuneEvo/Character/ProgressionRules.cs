using System;

namespace NeptuneEvo.Character
{
    // Character XP is distinct from battle-pass/profession experience.
    // Keep an earned level and its raw remainder when switching formula;
    // only explicit administrator corrections may lower a character's level.
    public static class ProgressionRules
    {
        public static long Threshold(int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level));
            return 4L * (level + 1L);
        }

        // Sum of the thresholds below this level. At int.MaxValue this
        // still fits in Int64, including two positive Int32 XP increments.
        private static long Cost(int level) => 2L * level * (level + 1L);

        private static void Validate(int level, int exp)
        {
            if (level < 0 || exp < 0) throw new ArgumentOutOfRangeException();
        }

        public static (int level, int exp) Grant(int level, int exp, int grant)
        {
            if (grant < 0) throw new ArgumentOutOfRangeException(nameof(grant));
            return AdjustExperience(level, exp, grant);
        }

        // Positive grants carry through all earned levels in logarithmic time.
        // Negative deltas are reserved for explicitly authorized admin commands.
        public static (int level, int exp) AdjustExperience(int level, int exp, int delta)
        {
            Validate(level, exp);
            long total = Math.Max(0L, checked(Cost(level) + exp + (long)delta));
            long low = delta >= 0 ? level : 0, high = int.MaxValue;
            while (low < high)
            {
                long mid = low + (high - low + 1) / 2;
                if (Cost((int)mid) <= total) low = mid;
                else high = mid - 1;
            }
            int nextLevel = (int)low;
            // Do not truncate/discard XP if the existing Int32 persistence
            // representation cannot hold the remainder at an extreme level.
            return (nextLevel, checked((int)(total - Cost(nextLevel))));
        }

        public static (int level, int exp) AdjustLevel(int level, int exp, int delta)
        {
            Validate(level, exp);
            int nextLevel = checked((int)Math.Max(0L, (long)level + delta));
            if (delta >= 0)
                return Grant(nextLevel, exp, 0); // preserve an old overflowing remainder too
            // Explicit demotion retains as much partial progress as the new
            // level permits, rather than immediately re-promoting the target.
            return (nextLevel, (int)Math.Min(exp, Threshold(nextLevel) - 1));
        }
    }
}
