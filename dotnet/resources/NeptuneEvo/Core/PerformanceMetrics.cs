using System;

namespace NeptuneEvo.Core
{
    // Bounded histograms: no per-sample allocation and no retained entity IDs.
    // Percentiles are upper bucket bounds (overflow bucket uses observed max).
    internal sealed class PerformanceWindow
    {
        private static readonly double[] BoundsMs =
            { 1, 2, 4, 8, 16, 24, 32, 50, 75, 100, 150, 250, 500, 1000, 2000, 5000, 10000, 30000, 60000, 120000, 300000 };
        private readonly object gate = new object();
        private readonly long[] buckets = new long[BoundsMs.Length + 1];
        private long count, errors;
        private double sum, max;

        public void Observe(double milliseconds, bool error = false)
        {
            if (milliseconds < 0 || double.IsNaN(milliseconds) || double.IsInfinity(milliseconds)) return;
            int bucket = 0;
            while (bucket < BoundsMs.Length && milliseconds > BoundsMs[bucket]) bucket++;
            lock (gate)
            {
                buckets[bucket]++;
                count++;
                if (error) errors++;
                sum += milliseconds;
                if (milliseconds > max) max = milliseconds;
            }
        }

        public PerformanceSnapshot Drain()
        {
            lock (gate)
            {
                var result = new PerformanceSnapshot(count, errors, count == 0 ? 0 : sum / count, max,
                    Percentile(.5), Percentile(.95), Percentile(.99));
                Array.Clear(buckets, 0, buckets.Length);
                count = errors = 0;
                sum = max = 0;
                return result;
            }
        }

        // Must be called under gate; never returns a value greater than the
        // bucket bound except for the explicit overflow bucket.
        private double Percentile(double fraction)
        {
            if (count == 0) return 0;
            long rank = (long)Math.Ceiling(count * fraction), cumulative = 0;
            for (int i = 0; i < buckets.Length; ++i)
            {
                cumulative += buckets[i];
                if (cumulative >= rank) return i < BoundsMs.Length ? BoundsMs[i] : max;
            }
            return max;
        }
    }

    internal readonly struct PerformanceSnapshot
    {
        public readonly long Count, Errors;
        public readonly double MeanMs, MaxMs, P50UpperMs, P95UpperMs, P99UpperMs;
        public PerformanceSnapshot(long count, long errors, double mean, double max, double p50, double p95, double p99)
        {
            Count = count; Errors = errors; MeanMs = mean; MaxMs = max;
            P50UpperMs = p50; P95UpperMs = p95; P99UpperMs = p99;
        }
    }

    internal sealed class PerformanceUpdateGaps
    {
        public readonly PerformanceWindow Window = new PerformanceWindow();
        private double? previous;
        // The Event.Update producer is the main game thread. A periodic window
        // drain leaves the anchor intact so a gap across windows is retained.
        public void Observe(double monotonicMs)
        {
            if (double.IsNaN(monotonicMs) || double.IsInfinity(monotonicMs)) return;
            if (!previous.HasValue) { previous = monotonicMs; return; }
            if (monotonicMs <= previous.Value) return;
            Window.Observe(monotonicMs - previous.Value);
            previous = monotonicMs;
        }
    }

    internal static class PerformanceOptions
    {
        public static bool IsEnabled(string value) => string.Equals(value, "1", StringComparison.Ordinal);
    }

    // One state transition per save pass. Pending includes capture and dispatch;
    // running begins only in the actual background callback. This is diagnostic
    // accounting, not an admission gate or a change to save serialization.
    internal sealed class PerformanceSavePasses
    {
        private readonly object gate = new object();
        private int pending, running, peakInFlight, peakRunning;
        private long sequence;
        public readonly PerformanceWindow Capture = new PerformanceWindow();
        public readonly PerformanceWindow Dispatch = new PerformanceWindow();
        public readonly PerformanceWindow Worker = new PerformanceWindow();
        public readonly PerformanceWindow Total = new PerformanceWindow();

        public Pass Begin(double now)
        {
            lock (gate)
            {
                pending++;
                if (pending + running > peakInFlight) peakInFlight = pending + running;
                return new Pass(this, now, ++sequence);
            }
        }

        public PerformanceQueueSnapshot Drain()
        {
            lock (gate)
            {
                var result = new PerformanceQueueSnapshot(pending, running, peakInFlight, peakRunning);
                peakInFlight = pending + running;
                peakRunning = running;
                return result;
            }
        }

        internal sealed class Pass
        {
            private readonly PerformanceSavePasses owner;
            private readonly double begin;
            public readonly long Sequence;
            private double captured, started;
            // Phase: capturing (0), waiting for worker (1), running (2), closed (3).
            private int phase;
            internal Pass(PerformanceSavePasses owner, double now, long sequence)
            {
                this.owner = owner; begin = now; Sequence = sequence;
            }

            public void Captured(double now)
            {
                lock (owner.gate)
                {
                    if (phase != 0) return;
                    captured = now;
                    owner.Capture.Observe(now - begin);
                    phase = 1;
                }
            }

            public void Started(double now)
            {
                lock (owner.gate)
                {
                    if (phase != 1) return;
                    started = now;
                    owner.Dispatch.Observe(now - captured);
                    owner.pending--;
                    owner.running++;
                    if (owner.running > owner.peakRunning) owner.peakRunning = owner.running;
                    phase = 2;
                }
            }

            public bool Finished(double now, bool error)
            {
                lock (owner.gate)
                {
                    if (phase == 3) return false;
                    if (phase == 2)
                    {
                        owner.running--;
                        owner.Worker.Observe(now - started, error);
                    }
                    else
                    {
                        owner.pending--;
                        if (phase == 0) owner.Capture.Observe(now - begin, error);
                        if (phase == 1) owner.Dispatch.Observe(now - captured, error);
                    }
                    owner.Total.Observe(now - begin, error);
                    phase = 3;
                    return true;
                }
            }
        }
    }

    internal readonly struct PerformanceQueueSnapshot
    {
        public readonly int Pending, Running, PeakInFlight, PeakRunning;
        public PerformanceQueueSnapshot(int pending, int running, int peakInFlight, int peakRunning)
        {
            Pending = pending; Running = running; PeakInFlight = peakInFlight; PeakRunning = peakRunning;
        }
    }
}
