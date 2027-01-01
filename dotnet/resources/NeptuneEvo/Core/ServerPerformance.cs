using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using Database;
using LinqToDB.Data;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    // Isolated performance diagnostics only. Off by default, fixed-size
    // windows, no SQL text, arguments, player identifiers or entity references.
    internal static class ServerPerformance
    {
        public static readonly bool Enabled =
            PerformanceOptions.IsEnabled(Environment.GetEnvironmentVariable("REGAL_PROFILE_SERVER"));
        private static readonly nLog Log = new nLog("REGAL.Performance");
        private static readonly PerformanceUpdateGaps UpdateGaps = new PerformanceUpdateGaps();
        private static readonly PerformanceSavePasses SavePasses = new PerformanceSavePasses();
        private static readonly PerformanceWindow ExplicitGc = new PerformanceWindow();
        private static readonly PerformanceWindow SqlCommands = new PerformanceWindow();
        private static readonly PerformanceWindow VehicleSave = new PerformanceWindow();
        private static readonly PerformanceWindow VehicleWait = new PerformanceWindow();
        private static readonly PerformanceWindow VehicleHold = new PerformanceWindow();
        private static readonly PerformanceWindow VehicleUpdate = new PerformanceWindow();
        public static readonly PerformanceWindow CharacterSave = new PerformanceWindow();
        public static readonly PerformanceWindow AccountSave = new PerformanceWindow();
        private static readonly double TickToMs = 1000d / Stopwatch.Frequency;
        private static long lastReport = Stopwatch.GetTimestamp();
        private static long lastAllocated = Enabled ? GC.GetTotalAllocatedBytes() : 0;
        private static long lastCpuMs = -1;
        private static int gen0 = Enabled ? GC.CollectionCount(0) : 0;
        private static int gen1 = Enabled ? GC.CollectionCount(1) : 0;
        private static int gen2 = Enabled ? GC.CollectionCount(2) : 0;

        public static double Stamp() => Enabled ? Stopwatch.GetTimestamp() * TickToMs : -1;
        public static void Observe(PerformanceWindow window, double start, bool error = false)
        {
            if (start >= 0) window.Observe(Stamp() - start, error);
        }

        public static void ObserveUpdate()
        {
            if (!Enabled) return;
            UpdateGaps.Observe(Stamp());
        }

        // Start/end markers let Event.Update gaps be correlated with the
        // existing explicit collection; this does not change GC policy.
        public static double BeginGc()
        {
            if (!Enabled) return -1;
            SafeLog("gc_begin " + MemorySummary());
            return Stamp();
        }

        public static void EndGc(double start, bool error)
        {
            if (start < 0) return;
            double ms = Stamp() - start;
            ExplicitGc.Observe(ms, error);
            SafeLog("gc_end elapsed_ms=" + Format(ms) + " error=" + (error ? "1" : "0") + " " + MemorySummary());
        }

        public static PerformanceSavePasses.Pass BeginSave()
        {
            if (!Enabled) return null;
            var pass = SavePasses.Begin(Stamp());
            SafeLog("save_begin pass=" + pass.Sequence);
            return pass;
        }

        public static void CaptureFinished(PerformanceSavePasses.Pass pass)
        {
            if (pass != null) pass.Captured(Stamp());
        }

        public static void WorkerStarted(PerformanceSavePasses.Pass pass)
        {
            if (pass == null) return;
            pass.Started(Stamp());
            SafeLog("save_worker_begin pass=" + pass.Sequence);
        }

        public static void FinishSave(PerformanceSavePasses.Pass pass, bool error)
        {
            if (pass == null) return;
            if (pass.Finished(Stamp(), error))
                SafeLog("save_end pass=" + pass.Sequence + " error=" + (error ? "1" : "0"));
        }

        // Trace ONLY the existing per-pass context. Use the provider's execution
        // elapsed time, not the count of repository calls. Ignore mapping, reader
        // disposal/completed, connection open and unrelated contexts. Do not call
        // the default trace logger (it can print SQL and parameters).
        public static void AttachSqlTrace(ServerBD db)
        {
            if (!Enabled) return;
            try
            {
                db.OnTraceConnection = ObserveSql;
                db.TraceSwitchConnection = new TraceSwitch("REGAL.Performance", "Periodic save command timing")
                    { Level = TraceLevel.Info };
            }
            catch
            {
                SafeLog("save_sql_trace_unavailable");
            }
        }

        private static void ObserveSql(TraceInfo info)
        {
            if (info.Operation != TraceOperation.ExecuteNonQuery && info.Operation != TraceOperation.ExecuteReader &&
                info.Operation != TraceOperation.ExecuteScalar) return;
            if (info.TraceInfoStep != TraceInfoStep.AfterExecute && info.TraceInfoStep != TraceInfoStep.Error) return;
            if (info.ExecutionTime.HasValue)
                SqlCommands.Observe(info.ExecutionTime.Value.TotalMilliseconds, info.TraceInfoStep == TraceInfoStep.Error);
        }

        // Called only after leaving the existing vehicleData lock. The tiny
        // timestamp reads within that lock avoid including histogram contention
        // in the lock-hold sample, and the original write remains synchronous.
        public static void RecordVehicle(double start, double wait, double enter, double exit,
            double sqlStart, double sqlEnd, bool error)
        {
            if (start < 0) return;
            if (enter >= 0 && wait >= 0) VehicleWait.Observe(enter - wait);
            if (exit >= 0 && enter >= 0) VehicleHold.Observe(exit - enter, error);
            if (sqlStart >= 0 && sqlEnd >= 0) VehicleUpdate.Observe(sqlEnd - sqlStart, error);
            Observe(VehicleSave, start, error);
        }

        // Invoked by the existing environment timer; at most one aggregate
        // report per minute and no new dispatcher/timer or database thread.
        public static void ReportIfDue()
        {
            if (!Enabled) return;
            long now = Stopwatch.GetTimestamp();
            long previous = Interlocked.Read(ref lastReport);
            if (now - previous < 60L * Stopwatch.Frequency ||
                Interlocked.CompareExchange(ref lastReport, now, previous) != previous) return;
            try
            {
                double windowSeconds = (now - previous) / (double)Stopwatch.Frequency;
                var queue = SavePasses.Drain();
                var report = new StringBuilder("window_sec=").Append(Format(windowSeconds))
                    .Append(" pending=").Append(queue.Pending).Append(" running=").Append(queue.Running)
                    .Append(" peak_in_flight=").Append(queue.PeakInFlight).Append(" peak_running=").Append(queue.PeakRunning);
                long allocated = GC.GetTotalAllocatedBytes();
                report.Append(" allocated_bytes_sec=").Append(Format((allocated - lastAllocated) / windowSeconds));
                lastAllocated = allocated;
                int next0 = GC.CollectionCount(0), next1 = GC.CollectionCount(1), next2 = GC.CollectionCount(2);
                report.Append(" gc_gen0=").Append(next0 - gen0).Append(" gc_gen1=").Append(next1 - gen1).Append(" gc_gen2=").Append(next2 - gen2);
                gen0 = next0; gen1 = next1; gen2 = next2;
                report.Append(' ').Append(MemorySummary());
                using (var process = Process.GetCurrentProcess())
                {
                    long cpuMs = (long)process.TotalProcessorTime.TotalMilliseconds;
                    if (lastCpuMs >= 0) report.Append(" process_cpu_ms=").Append(cpuMs - lastCpuMs);
                    lastCpuMs = cpuMs;
                }
                Append(report, "update_gap", UpdateGaps.Window);
                Append(report, "explicit_gc", ExplicitGc);
                Append(report, "save_capture", SavePasses.Capture);
                Append(report, "save_dispatch", SavePasses.Dispatch);
                Append(report, "save_worker", SavePasses.Worker);
                Append(report, "save_total", SavePasses.Total);
                Append(report, "character_save", CharacterSave);
                Append(report, "account_save", AccountSave);
                Append(report, "periodic_sql_command", SqlCommands);
                Append(report, "vehicle_save", VehicleSave);
                Append(report, "vehicle_lock_wait", VehicleWait);
                Append(report, "vehicle_lock_hold", VehicleHold);
                Append(report, "vehicle_update_call", VehicleUpdate);
                SafeLog(report.ToString());
            }
            catch
            {
                SafeLog("summary_unavailable");
            }
        }

        private static void Append(StringBuilder report, string name, PerformanceWindow window)
        {
            var s = window.Drain();
            report.Append(' ').Append(name).Append("={n:").Append(s.Count).Append(",err:").Append(s.Errors)
                .Append(",mean_ms:").Append(Format(s.MeanMs)).Append(",max_ms:").Append(Format(s.MaxMs))
                .Append(",p50_upper_ms:").Append(Format(s.P50UpperMs)).Append(",p95_upper_ms:")
                .Append(Format(s.P95UpperMs)).Append(",p99_upper_ms:").Append(Format(s.P99UpperMs)).Append('}');
        }

        private static string MemorySummary()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                return "managed_heap_est_bytes=" + GC.GetTotalMemory(false) + " rss_bytes=" + process.WorkingSet64;
            }
            catch { return "memory_unavailable"; }
        }

        private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        private static void SafeLog(string message)
        {
            try { Log.Write(DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + " " + message); }
            catch { /* Observability must not affect gameplay or persistence. */ }
        }
    }
}
