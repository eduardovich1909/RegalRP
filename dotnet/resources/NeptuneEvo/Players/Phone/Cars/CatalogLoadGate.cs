namespace NeptuneEvo.Players.Phone.Cars
{
    // One expensive catalog snapshot per half second per connected session.
    // Rejected requests do not extend the window or hold a global actor lock.
    internal sealed class CatalogLoadGate
    {
        internal const int IntervalMs = 500;
        private readonly object sync = new object();
        private long lastStarted = -1;

        internal bool TryStart(long now, out int retryAfterMs)
        {
            lock (sync)
            {
                retryAfterMs = IntervalMs;
                if (now < 0 || (lastStarted >= 0 && now < lastStarted)) return false;
                if (lastStarted >= 0)
                {
                    long elapsed = now - lastStarted;
                    if (elapsed < IntervalMs)
                    {
                        retryAfterMs = IntervalMs - (int)elapsed;
                        return false;
                    }
                }
                lastStarted = now;
                retryAfterMs = 0;
                return true;
            }
        }
    }
}
