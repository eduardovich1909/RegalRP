using System;

namespace NeptuneEvo.Core
{
    internal enum ExamResult { Pending, Checkpoint, Passed, Failed, Ignored }

    internal readonly struct ExamPosition
    {
        public readonly double X, Y, Z;
        public ExamPosition(double x, double y, double z) { X = x; Y = y; Z = z; }
        public bool IsFinite => !(double.IsNaN(X) || double.IsInfinity(X) ||
                                  double.IsNaN(Y) || double.IsInfinity(Y) ||
                                  double.IsNaN(Z) || double.IsInfinity(Z));
        public double Distance(ExamPosition other) => Math.Sqrt(
            Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2) + Math.Pow(Z - other.Z, 2));
        public bool Near(ExamPosition other) => Math.Abs(Z - other.Z) <= 4 && Distance(other) <= 8;
    }

    // Only the server invokes Observe with native vehicle position and seat/ownership checks.
    internal sealed class DrivingExamRules
    {
        private readonly ExamPosition[] route;
        private long createdAt;
        private ExamPosition previous, segmentStart;
        private long previousAt, segmentAt;
        private bool started, terminal, clockReset;
        // Conservative clearance for the largest school vehicle (truck).
        // No client positions/choice; the caller snapshots native obstacles.
        internal static bool TrySelectSpawn(ExamPosition[] candidates, ExamPosition[] obstacles, out int selected)
        {
            selected = -1;
            if (candidates == null || obstacles == null) return false;
            foreach (var obstacle in obstacles)
                if (!obstacle.IsFinite) return false;
            for (int index = 0; index < candidates.Length; index++)
            {
                var candidate = candidates[index];
                if (!candidate.IsFinite) continue;
                bool blocked = false;
                foreach (var obstacle in obstacles)
                    if (candidate.Distance(obstacle) <= 12) { blocked = true; break; }
                if (!blocked) { selected = index; return true; }
            }
            return false;
        }

        public int NextCheckpoint { get; private set; }
        public bool HasStarted => started;

        public DrivingExamRules(ExamPosition[] route, ExamPosition spawn, long now)
        {
            if (route == null || route.Length == 0) throw new ArgumentException(nameof(route));
            this.route = (ExamPosition[])route.Clone();
            segmentStart = previous = spawn;
            createdAt = previousAt = segmentAt = now;
        }

        // The native setup can occur before a durable debit. Start the exam's clock
        // once after that commit, so waiting for persistence never consumes exam time.
        public bool ResetBeforeStart(long now)
        {
            if (clockReset || started || terminal || now < createdAt) return false;
            createdAt = previousAt = segmentAt = now;
            clockReset = true;
            return true;
        }

        private ExamResult Fail() { terminal = true; return ExamResult.Failed; }

        public ExamResult Observe(long now, ExamPosition position, bool isDriver, bool valid)
        {
            if (terminal || now <= previousAt) return ExamResult.Ignored;
            if (!valid || !position.IsFinite || now - createdAt > 600000) return Fail();
            if (!started)
            {
                if (now - createdAt > 30000) return Fail();
                if (!isDriver) return ExamResult.Pending;
                if (!position.Near(previous)) return Fail();
                started = true;
                previousAt = segmentAt = now;
                previous = segmentStart = position;
                return ExamResult.Pending;
            }
            if (!isDriver) return Fail();
            // Anti-teleport plausibility with 4 m network jitter tolerance, capped sample gap.
            if (position.Distance(previous) > 4 + 40 * Math.Min(now - previousAt, 5000) / 1000.0)
                return Fail();
            previous = position;
            previousAt = now;
            if (!position.Near(route[NextCheckpoint])) return ExamResult.Pending;
            // Do not mistake overlapping checkpoints or accumulated jitter for legitimate travel.
            double minimumMillis = segmentStart.Distance(position) / 40 * 1000;
            if (now - segmentAt < minimumMillis) return Fail();
            segmentStart = position;
            segmentAt = now;
            if (++NextCheckpoint == route.Length)
            {
                terminal = true;
                return ExamResult.Passed;
            }
            return ExamResult.Checkpoint;
        }
    }
}
