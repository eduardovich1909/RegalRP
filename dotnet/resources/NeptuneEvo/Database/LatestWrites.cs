using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Database
{
    // One immutable write per key. Acknowledge only the exact persisted snapshot:
    // new changes arriving during IO or a failed database write remain queued.
    public sealed class LatestWrites<TKey, TValue>
    {
        public sealed class Entry
        {
            public TKey Key { get; }
            public TValue Value { get; }
            internal Entry(TKey key, TValue value) { Key = key; Value = value; }
        }

        private readonly object gate = new object();
        private readonly Dictionary<TKey, Entry> pending = new Dictionary<TKey, Entry>();
        public int Count { get { lock (gate) return pending.Count; } }

        public bool Put(TKey key, TValue value, Func<TValue, bool> replace = null)
        {
            lock (gate)
            {
                if (pending.TryGetValue(key, out var previous) && replace != null && !replace(previous.Value))
                    return false;
                pending[key] = new Entry(key, value);
                return true;
            }
        }

        public bool TryPeek(TKey key, out Entry entry)
        {
            lock (gate) return pending.TryGetValue(key, out entry);
        }

        public Entry[] Snapshot()
        {
            lock (gate) return pending.Values.ToArray();
        }

        public bool Acknowledge(Entry entry)
        {
            if (entry == null) return false;
            lock (gate)
            {
                if (!pending.TryGetValue(entry.Key, out var current) || !ReferenceEquals(current, entry)) return false;
                return pending.Remove(entry.Key);
            }
        }
    }
}
