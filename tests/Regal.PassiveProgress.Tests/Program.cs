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
// Active time is only prospective after real evidence; no reconnect/AFK backfill.
var active=new PassiveActivityWindow();
active.Start(1000);
Equal(active.Sample(6000,true,false,120000),0);
Equal(active.Sample(11000,true,true,120000),0);
Equal(active.IsActive,true);
Equal(active.Sample(21000,true,false,120000),10000);
Equal(active.Sample(131001,true,false,120000),110000);
Equal(active.IsActive,false);
Equal(active.Sample(500000,true,false,120000),0);
Equal(active.Sample(505000,true,true,120000),0);
Equal(active.Sample(510000,true,false,120000),5000);
Equal(active.Sample(510000,true,true,120000),0);
Equal(active.Sample(509999,true,true,120000),0);
Equal(active.Sample(515000,false,true,120000),0);
Equal(active.IsActive,false);
Equal(active.Sample(520000,true,false,120000),0);
Equal(active.Sample(525000,true,true,120000),0);
Equal(active.Sample(530000,true,false,120000),5000);
Equal(PassiveActivityWindow.TimeoutMilliseconds(0),120000);
Equal(PassiveActivityWindow.TimeoutMilliseconds(30),30000);
Equal(PassiveActivityWindow.TimeoutMilliseconds(900),120000);
var movement=new PassiveMovementEvidence();
Equal(movement.Observe(1000,new PassiveMovementSample(0,0,0,0,-1)),false);
Equal(movement.Observe(6000,new PassiveMovementSample(0,0,0,0,-1)),false);
Equal(movement.Observe(11000,new PassiveMovementSample(1,0,0,0,-1)),true);
Equal(movement.Observe(16000,new PassiveMovementSample(500,0,0,0,-1)),false); // teleport
Equal(movement.Observe(21000,new PassiveMovementSample(501,0,0,9,-1)),false); // dimension
Equal(movement.Observe(26000,new PassiveMovementSample(510,0,0,9,-2)),false); // passenger
Equal(movement.Observe(31000,new PassiveMovementSample(520,0,0,9,-2)),false);
Equal(movement.Observe(36000,new PassiveMovementSample(520,0,0,9,44)),false); // new driver
Equal(movement.Observe(41000,new PassiveMovementSample(570,0,0,9,44)),true);
Equal(movement.Observe(46000,new PassiveMovementSample(float.NaN,0,0,9,44)),false);
Equal(movement.Observe(51000,new PassiveMovementSample(570,0,0,9,44)),false);
Equal(movement.Observe(51000,new PassiveMovementSample(580,0,0,9,44)),false); // duplicate
var measured=new PassivePlaytimeClock();measured.Start(1000);
measured.AddActiveElapsed(15000);Equal(measured.TryQueue(),false);
Equal(measured.TryQueue(true),true);Equal(measured.TryTakeQueued(out var pausedBatch),true);
Equal(pausedBatch.Milliseconds,15000);
measured.AddActiveElapsed(7000);
Equal(measured.Complete(pausedBatch,PassiveWriteOutcome.Applied),true);
Equal(measured.PendingMilliseconds,7000L);
measured.Close(20000,false);
Equal(measured.TryTakeClosed(out var pausedFinal),true);Equal(pausedFinal.Milliseconds,7000);
// Compose measured active evidence with persisted XP: 59 min then a
// disconnected gap and a resumed session's one verified minute.
var sessionA=new PassiveActivityWindow();sessionA.Start(1);
Equal(sessionA.Sample(2,true,true,120000),0);
int eligibleA=0;
for(long t=5002;t<=3540002;t+=5000)eligibleA+=sessionA.Sample(t,true,true,120000);
Equal(eligibleA,3540000);
var savedA=PassiveProgressRules.Accrue(0,0,0,eligibleA);
Equal(savedA.Earned,0);Equal(savedA.Remainder,3540000);
var sessionB=new PassiveActivityWindow();sessionB.Start(86400000);
Equal(sessionB.Sample(86405000,true,false,120000),0); // relog/idle grants nothing
Equal(sessionB.Sample(86410000,true,true,120000),0); // resume prospectively
int eligibleB=0;
for(long t=86415000;t<=86470000;t+=5000)eligibleB+=sessionB.Sample(t,true,true,120000);
Equal(eligibleB,60000);
var savedB=PassiveProgressRules.Accrue(savedA.Level,savedA.Exp,savedA.Remainder,eligibleB);
Equal(savedB.Earned,1);Equal(savedB.Remainder,0);Equal(savedB.Exp,1);
var capped=new PassiveActivityWindow();capped.Start(1);
capped.Sample(2,true,true,600000);
Equal(capped.Sample(900002,true,false,600000),120000); // stalled scheduler bounded
Equal(capped.IsActive,false);
// Multiple server signals can share a monotonic millisecond. They may
// establish/revoke eligibility without granting credit for that timestamp.
var simultaneous=new PassiveActivityWindow();simultaneous.Start(100);
Equal(simultaneous.Sample(100,true,true,120000),0);
Equal(simultaneous.IsActive,true);
Equal(simultaneous.Sample(110,true,false,120000),10);
Equal(simultaneous.Sample(110,false,false,120000),0);
Equal(simultaneous.IsActive,false);
Equal(simultaneous.Sample(109,true,true,120000),0);
Equal(simultaneous.IsActive,false);
Console.WriteLine($"{tests} passive progress checks passed.");
