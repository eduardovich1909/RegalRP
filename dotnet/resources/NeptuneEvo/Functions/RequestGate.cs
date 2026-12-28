using System.Collections.Generic;

namespace NeptuneEvo.Functions
{
    public sealed class RequestGate<TKey>
    {
        private readonly object sync = new object();
        private readonly HashSet<TKey> active = new HashSet<TKey>();
        public bool TryEnter(TKey key) { lock (sync) return active.Add(key); }
        public bool IsActive(TKey key) { lock (sync) return active.Contains(key); }
        public void Exit(TKey key) { lock (sync) active.Remove(key); }
    }
}
