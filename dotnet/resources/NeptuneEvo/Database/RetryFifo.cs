using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NeptuneEvo.Database
{
    // One writer drains ordered entries; an item stays queued until the DB confirms it.
    // Includes an in-flight entry in Count, so shutdown cannot mistake it for saved.
    public sealed class RetryFifo<T>
    {
        private readonly object sync = new object();
        private readonly Queue<T> queue = new Queue<T>();
        private readonly SemaphoreSlim drainGate = new SemaphoreSlim(1,1);
        public int Count { get { lock (sync) return queue.Count; } }
        public void Add(T value) { lock (sync) queue.Enqueue(value); }

        public async Task<bool> DrainAsync(Func<T, Task<bool>> persist, int maxBatch = 500)
        {
            if (maxBatch <= 0) throw new ArgumentOutOfRangeException(nameof(maxBatch));
            await drainGate.WaitAsync().ConfigureAwait(false);
            try
            {
                for (int i = 0; i < maxBatch; i++)
                {
                    T value;
                    lock (sync)
                    {
                        if (queue.Count == 0) return true;
                        value = queue.Peek();
                    }
                    if (!await persist(value).ConfigureAwait(false)) return false;
                    lock (sync) queue.Dequeue();
                }
                return Count == 0;
            }
            finally { drainGate.Release(); }
        }
    }
}
