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

    // Server-observed activity is prospective. A click or movement after a
    // long pause never grants the preceding idle interval.
    internal sealed class PassiveActivityWindow
    {
        public const int SampleMilliseconds=5000;
        private long? lastTick, activeUntil;
        public bool IsActive { get; private set; }

        public static int TimeoutMilliseconds(int seconds)=>seconds>=30&&seconds<=600?seconds*1000:120000;
        public void Start(long now) { if(!lastTick.HasValue)lastTick=now; }

        public int Sample(long now,bool eligible,bool evidence,int timeoutMilliseconds)
        {
            if(!lastTick.HasValue||now<lastTick.Value)return 0;
            // A real server action and the periodic sample can share the same
            // monotonic millisecond. Update eligibility but add zero elapsed.
            long previous=lastTick.Value;
            lastTick=now;
            if(!eligible)
            {activeUntil=null;IsActive=false;return 0;}
            int elapsed=activeUntil.HasValue?(int)Math.Min(PassiveProgressRules.MaxObservationMilliseconds,
                Math.Max(0,Math.Min(now,activeUntil.Value)-previous)):0;
            if(evidence)activeUntil=checked(now+timeoutMilliseconds);
            IsActive=activeUntil.HasValue&&now<activeUntil.Value;
            return elapsed;
        }
    }

    // Negative mode: -1 on foot; -2 passenger/unobservable. Otherwise the
    // observed current driver vehicle ID. Dimension/mode changes re-anchor.
    internal readonly struct PassiveMovementSample
    {
        public readonly double X,Y,Z;
        public readonly uint Dimension;
        public readonly long Mode;
        public PassiveMovementSample(double x,double y,double z,uint dimension,long mode)
        {X=x;Y=y;Z=z;Dimension=dimension;Mode=mode;}
        public bool Finite=>!double.IsNaN(X)&&!double.IsInfinity(X)&&!double.IsNaN(Y)&&!double.IsInfinity(Y)&&!double.IsNaN(Z)&&!double.IsInfinity(Z);
    }

    internal sealed class PassiveMovementEvidence
    {
        private PassiveMovementSample? previous;
        private long previousTick;
        public void Reset()=>previous=null;

        public bool Observe(long now,PassiveMovementSample current)
        {
            if(!current.Finite||current.Mode<-1){Reset();return false;}
            if(previous.HasValue&&now<=previousTick)return false;
            var old=previous;long elapsed=now-previousTick;
            previous=current;previousTick=now;
            if(!old.HasValue||elapsed>15000||old.Value.Dimension!=current.Dimension||old.Value.Mode!=current.Mode)return false;
            double dx=current.X-old.Value.X,dy=current.Y-old.Value.Y,dz=current.Z-old.Value.Z;
            double distanceSquared=dx*dx+dy*dy+dz*dz;
            double maxDistance=(current.Mode==-1?12:150)*elapsed/1000.0;
            return dx*dx+dy*dy>=0.75*0.75&&distanceSquared<=maxDistance*maxDistance;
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

        // Only the XP runtime supplies a measured eligible overlap from its
        // monotonic activity window; the survival clock continues Observe().
        public void AddActiveElapsed(int eligibleMilliseconds)
        {
            if(!started||Closed||Frozen||eligibleMilliseconds<=0||eligibleMilliseconds>PassiveProgressRules.MaxObservationMilliseconds)return;
            PendingMilliseconds=checked(PendingMilliseconds+eligibleMilliseconds);
        }

        public bool TryQueue(bool flushPartial=false)
        {
            if (Closed || Frozen || queued || InFlight || PendingMilliseconds < (flushPartial ? 1 : PassiveProgressRules.CheckpointMilliseconds))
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
