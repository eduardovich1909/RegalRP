using System;
using System.Diagnostics;

namespace NeptuneEvo.Core
{
    // Monotonic time, not the wall clock or a client-provided idle counter.
    public static class VehicleIdleRules
    {
        public const long IdleMilliseconds=300_000;
        public static long NowMs()=>(long)(Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency);
        public static bool Due(long since,long now)=>since>=0&&now>=since&&now-since>=IdleMilliseconds;
    }
}
