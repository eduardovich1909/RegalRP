using System;

namespace NeptuneEvo.Character
{
    internal enum PassiveWriteOutcome { Applied, Retry, Unknown }

    internal readonly struct PassiveProgressResult
    {
        public readonly int Level, Exp, Remainder, Earned;
        public PassiveProgressResult(int level, int exp, int remainder, int earned)
        { Level = level; Exp = exp; Remainder = remainder; Earned = earned; }
    }

    internal static class PassiveProgressRules
    {
        public const int HourMilliseconds = 3600000;
        public const int CheckpointMilliseconds = 30000;
        public const int MaxObservationMilliseconds = 120000;
        public const int MaxBatchMilliseconds = HourMilliseconds;

        public static bool ValidRemainder(int milliseconds) => milliseconds >= 0 && milliseconds < HourMilliseconds;

        public static PassiveProgressResult Accrue(int level, int exp, int remainder, int elapsed)
        {
            if (level < 0 || exp < 0 || !ValidRemainder(remainder) || elapsed <= 0 || elapsed > MaxBatchMilliseconds)
                throw new ArgumentOutOfRangeException();
            int total = remainder + elapsed;
            int earned = total / HourMilliseconds;
            var progress = earned == 0 ? (level, exp) : ProgressionRules.Grant(level, exp, earned);
            return new PassiveProgressResult(progress.Item1, progress.Item2, total % HourMilliseconds, earned);
        }
    }

    internal readonly struct PassiveProgressBatch
    {
        public readonly long Token;
        public readonly int Milliseconds;
        public PassiveProgressBatch(long token, int milliseconds) { Token = token; Milliseconds = milliseconds; }
    }

    // One instance per exact spawned character/session. Callers hold the containing
    // state lock when sampling, reserving or completing; never hold it over DB I/O.
    internal sealed class PassivePlaytimeClock
    {
        private bool started, queued;
        private long? lastTick;
        private long sequence;
        private PassiveProgressBatch inFlight;
        public long PendingMilliseconds { get; private set; }
        public bool Closed { get; private set; }
        public bool Frozen { get; private set; }
        public bool InFlight => inFlight.Token != 0;

        public void Start(long now)
        {
            if (started || Closed || Frozen) return;
            started = true;
            lastTick = now;
        }

        public void Observe(long now, bool eligible)
        {
            if (!started || Closed || Frozen) return;
            if (!eligible) { lastTick = null; return; }
            if (!lastTick.HasValue) { lastTick = now; return; }
            if (now <= lastTick.Value) return; // replay/overlap/backwards sample
            long elapsed = Math.Min(now - lastTick.Value, PassiveProgressRules.MaxObservationMilliseconds);
            lastTick = now;
            PendingMilliseconds = checked(PendingMilliseconds + elapsed);
        }

        public void Close(long now, bool eligible)
        {
            if (Closed) return;
            Observe(now, eligible);
            Closed = true;
            lastTick = null;
            queued = false;
        }

        public bool TryQueue()
        {
            if (Closed || Frozen || queued || InFlight || PendingMilliseconds < PassiveProgressRules.CheckpointMilliseconds)
                return false;
            queued = true;
            return true;
        }

        public bool TryTakeQueued(out PassiveProgressBatch batch)
        {
            batch = default;
            if (!queued) return false;
            queued = false;
            return !Closed && Reserve(out batch);
        }

        // An authoritative item use must settle earlier online time first.
        // Do not steal a worker reservation; cancel only a queued, unreserved batch.
        public bool TryTakeImmediate(out PassiveProgressBatch batch)
        {
            batch = default;
            if (Closed || Frozen || InFlight) return false;
            queued = false;
            return Reserve(out batch);
        }

        public bool TryTakeClosed(out PassiveProgressBatch batch)
        {
            batch = default;
            return Closed && Reserve(out batch);
        }

        private bool Reserve(out PassiveProgressBatch batch)
        {
            batch = default;
            if (Frozen || InFlight || PendingMilliseconds <= 0) return false;
            inFlight = batch = new PassiveProgressBatch(++sequence,
                (int)Math.Min(PendingMilliseconds, PassiveProgressRules.MaxBatchMilliseconds));
            return true;
        }

        public bool Complete(PassiveProgressBatch batch, PassiveWriteOutcome outcome)
        {
            if (!InFlight || batch.Token != inFlight.Token || batch.Milliseconds != inFlight.Milliseconds) return false;
            if (outcome == PassiveWriteOutcome.Applied) PendingMilliseconds -= inFlight.Milliseconds;
            else if (outcome == PassiveWriteOutcome.Unknown)
            {
                // Commit acknowledgement is not proof of rollback. Reload the persisted
                // remainder next login; never replay a possibly committed interval.
                Frozen = true;
                queued = false;
                PendingMilliseconds = 0;
            }
            inFlight = default;
            return true;
        }
    }
}
