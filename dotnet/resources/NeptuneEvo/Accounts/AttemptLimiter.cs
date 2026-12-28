using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Accounts
{
    // Bounded per-address and per-account rate limit. Reconnects do not reset it.
    public static class AttemptLimiter
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Queue<DateTime>> Attempts = new Dictionary<string, Queue<DateTime>>();
        public static bool TryAcquire(string scope, string address, string account, DateTime now, int limit = 6)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 128 ||
                string.IsNullOrWhiteSpace(account) || account.Length > 254) return false;
            var keys = new[] {scope + ":ip:" + address, scope + ":account:" + account.ToLowerInvariant()};
            lock (Gate)
            {
                var cutoff = now.AddMinutes(-1);
                foreach (var key in Attempts.Where(x => x.Value.Count == 0 || x.Value.Last() <= cutoff).Select(x => x.Key).ToList())
                    Attempts.Remove(key);
                foreach (var key in keys)
                {
                    if (!Attempts.TryGetValue(key, out var q))
                    {
                        if (Attempts.Count >= 10000) return false;
                        q = new Queue<DateTime>(); Attempts[key] = q;
                    }
                    while (q.Count > 0 && q.Peek() <= cutoff) q.Dequeue();
                    if (q.Count >= limit) return false;
                }
                foreach (var key in keys) Attempts[key].Enqueue(now);
                return true;
            }
        }
    }
}
