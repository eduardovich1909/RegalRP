using NeptuneEvo.Core;
int tests=0;
void Equal<T>(T actual,T expected)
{
    if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"Expected {expected}, got {actual}");
    tests++;
}
var window=new PerformanceWindow();
window.Observe(1);window.Observe(3);window.Observe(20);window.Observe(950,true);
var snapshot=window.Drain();
Equal(snapshot.Count,4L);Equal(snapshot.Errors,1L);Equal(snapshot.MaxMs,950d);
Equal(snapshot.MeanMs,243.5);Equal(snapshot.P50UpperMs,4d);Equal(snapshot.P95UpperMs,1000d);Equal(snapshot.P99UpperMs,1000d);
Equal(window.Drain().Count,0L);
window.Observe(-1);window.Observe(double.NaN);window.Observe(double.PositiveInfinity);
Equal(window.Drain().Count,0L);
window.Observe(9999999);Equal(window.Drain().P95UpperMs,9999999d);
var gap=new PerformanceUpdateGaps();
gap.Observe(double.NaN);
gap.Observe(100);gap.Observe(116);gap.Observe(116);gap.Observe(115);gap.Observe(616);
var gaps=gap.Window.Drain();
Equal(gaps.Count,2L);Equal(gaps.MaxMs,500d);Equal(gaps.MeanMs,258d);
// Draining does not erase the next gap's anchor.
gap.Observe(632);Equal(gap.Window.Drain().MaxMs,16d);
gap.Observe(double.PositiveInfinity);gap.Observe(648);Equal(gap.Window.Drain().MaxMs,16d);
var tracker=new PerformanceSavePasses();
var a=tracker.Begin(100);a.Captured(110);
var b=tracker.Begin(112);
Equal(a.Sequence+1,b.Sequence);
var counted=tracker.Drain();
Equal(counted.Pending,2);Equal(counted.Running,0);Equal(counted.PeakInFlight,2);
a.Started(120);b.Captured(122);b.Started(130);
counted=tracker.Drain();Equal(counted.Pending,0);Equal(counted.Running,2);Equal(counted.PeakRunning,2);
Equal(a.Finished(150,false),true);Equal(a.Finished(155,false),false);Equal(b.Finished(170,true),true);
counted=tracker.Drain();Equal(counted.Pending,0);Equal(counted.Running,0);Equal(counted.PeakRunning,2);
Equal(tracker.Capture.Drain().Count,2L);Equal(tracker.Dispatch.Drain().MeanMs,9d);
Equal(tracker.Worker.Drain().MeanMs,35d);
snapshot=tracker.Total.Drain();Equal(snapshot.Count,2L);Equal(snapshot.Errors,1L);Equal(snapshot.MaxMs,58d);
// Dispatch failure or aborted capture never leaks an in-flight gauge.
var c=tracker.Begin(200);c.Finished(204,true);c.Started(205);c.Captured(206);
Equal(tracker.Drain().Pending,0);Equal(tracker.Drain().Running,0);Equal(tracker.Total.Drain().Errors,1L);
var d=tracker.Begin(210);d.Captured(211);d.Finished(212,true);
Equal(tracker.Drain().Pending,0);Equal(tracker.Total.Drain().Errors,1L);
Parallel.For(0,10000,i=>window.Observe(i%10,i%100==0));
snapshot=window.Drain();Equal(snapshot.Count,10000L);Equal(snapshot.Errors,100L);Equal(snapshot.MaxMs,9d);
long drainedCount=0;
var writers=Task.Run(()=>Parallel.For(0,20000,i=>window.Observe(i%10)));
while(!writers.IsCompleted)
{
    drainedCount+=window.Drain().Count;
    Thread.Yield();
}
writers.GetAwaiter().GetResult();
drainedCount+=window.Drain().Count;
Equal(drainedCount,20000L);
Equal(PerformanceOptions.IsEnabled(null),false);Equal(PerformanceOptions.IsEnabled("0"),false);Equal(PerformanceOptions.IsEnabled("1"),true);
Console.WriteLine($"PASS {tests} deterministic server performance checks");
