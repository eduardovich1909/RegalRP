using NeptuneEvo.Character;
int tests=0;
void Equal<T>(T actual,T expected)
{
    if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"Expected {expected}, got {actual}");
    tests++;
}
void Throws<T>(Action action) where T:Exception
{
    try{action();}catch(T){tests++;return;}throw new Exception($"Expected {typeof(T).Name}");
}
var first=PassiveProgressRules.Accrue(0,0,0,3540000);
Equal(first.Earned,0);Equal(first.Remainder,3540000);Equal(first.Exp,0);
var reconnect=PassiveProgressRules.Accrue(first.Level,first.Exp,first.Remainder,60000);
Equal(reconnect.Earned,1);Equal(reconnect.Remainder,0);Equal(reconnect.Exp,1);
var boundary=PassiveProgressRules.Accrue(0,3,3599999,1);
Equal(boundary.Level,1);Equal(boundary.Exp,0);Equal(boundary.Earned,1);
Equal(PassiveProgressRules.Accrue(5,100,0,1).Level,5); // no earned XP: preserve raw pending remainder
Equal(PassiveProgressRules.Accrue(5,100,3599999,1).Level,8);
Equal(PassiveProgressRules.Accrue(0,0,3599999,3600000).Remainder,3599999);
Throws<ArgumentOutOfRangeException>(()=>PassiveProgressRules.Accrue(0,0,3600000,1));
Throws<ArgumentOutOfRangeException>(()=>PassiveProgressRules.Accrue(0,0,0,3600001));
Throws<ArgumentOutOfRangeException>(()=>PassiveProgressRules.Accrue(0,0,0,0));
Throws<OverflowException>(()=>PassiveProgressRules.Accrue(int.MaxValue,int.MaxValue,3599999,1));
var clock=new PassivePlaytimeClock();
clock.Observe(100000,true);Equal(clock.PendingMilliseconds,0L); // not spawned/started
clock.Start(100000);clock.Start(110000); // duplicate spawn never resets anchor
clock.Observe(130000,true);clock.Observe(130000,true);clock.Observe(120000,true);
Equal(clock.PendingMilliseconds,30000L);
Equal(clock.TryQueue(),true);Equal(clock.TryQueue(),false);
Equal(clock.TryTakeQueued(out var a),true);Equal(a.Milliseconds,30000);
Equal(clock.TryQueue(),false);Equal(clock.TryTakeQueued(out _),false);
clock.Observe(160000,true);Equal(clock.PendingMilliseconds,60000L);
Equal(clock.Complete(a,PassiveWriteOutcome.Applied),true);Equal(clock.PendingMilliseconds,30000L);
Equal(clock.Complete(a,PassiveWriteOutcome.Applied),false);Equal(clock.PendingMilliseconds,30000L);
Equal(clock.TryQueue(),true);Equal(clock.TryTakeQueued(out var b),true);
Equal(clock.Complete(b,PassiveWriteOutcome.Retry),true);Equal(clock.PendingMilliseconds,30000L);
Equal(clock.TryQueue(),true);Equal(clock.TryTakeQueued(out var c),true);
Equal(clock.Complete(b,PassiveWriteOutcome.Applied),false);Equal(clock.Complete(c,PassiveWriteOutcome.Unknown),true);
Equal(clock.Frozen,true);Equal(clock.PendingMilliseconds,0L);clock.Observe(190000,true);Equal(clock.TryQueue(),false);
clock=new PassivePlaytimeClock();clock.Start(1000);clock.Observe(10000000,true);
Equal(clock.PendingMilliseconds,PassiveProgressRules.MaxObservationMilliseconds);
clock.Observe(10000010,false);clock.Observe(20000000,true); // ineligible gap ignored
Equal(clock.PendingMilliseconds,PassiveProgressRules.MaxObservationMilliseconds);
clock.Close(20000005,true);clock.Close(30000000,true);clock.Observe(30000000,true);
Equal(clock.PendingMilliseconds,PassiveProgressRules.MaxObservationMilliseconds+5L);Equal(clock.Closed,true);
Equal(clock.TryQueue(),false);Equal(clock.TryTakeClosed(out var final),true);
Equal(final.Milliseconds,PassiveProgressRules.MaxObservationMilliseconds+5);
Equal(clock.TryTakeClosed(out _),false);Equal(clock.Complete(final,PassiveWriteOutcome.Retry),true);
Equal(clock.TryTakeClosed(out var retryFinal),true);Equal(clock.Complete(retryFinal,PassiveWriteOutcome.Applied),true);
Equal(clock.TryTakeClosed(out _),false);
Console.WriteLine($"{tests} passive progress checks passed.");
