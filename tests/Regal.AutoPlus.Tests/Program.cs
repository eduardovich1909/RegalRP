using NeptuneEvo.Players.Phone.Cars;
int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); checks++; }
var snapshot = new NativePlateSnapshot<object>();
var registered = new object();
var other = new object();
Check(snapshot.Matches("A1", null), "missing live and registered is absent");
Check(!snapshot.Matches("A1", registered), "registry-only vehicle is ambiguous");
Check(!snapshot.Matches(null, null), "invalid plate is not absent");
snapshot.Add("A1", registered);
Check(snapshot.Matches("A1", registered), "sole exact reference matches");
Check(!snapshot.Matches("A1", other), "different registered reference is ambiguous");
Check(!snapshot.Matches("A1", null), "unregistered living vehicle is ambiguous");
snapshot.Add("A1", other);
Check(!snapshot.Matches("A1", registered) && !snapshot.Matches("A1", other), "same canonical plate on two vehicles is ambiguous");
snapshot.Add("B2", other); snapshot.Add("B2", other);
Check(!snapshot.Matches("B2", other), "duplicated enumeration of same handle remains ambiguous");
snapshot.Add(null, registered);
Check(snapshot.Matches("C3", null), "invalid unrelated native plate does not taint valid registry");
var next = new NativePlateSnapshot<object>();
next.Add("A1", other);
Check(next.Matches("A1", other) && !next.Matches("A1", registered), "fresh request sees replaced native identity");
for (int i = 0; i < 5000; i++) next.Add("X" + i, new object());
Check(next.Matches("A1", other) && next.Matches("Z99", null), "large world preserves exact independent lookup");
Console.WriteLine($"{checks} native plate catalog checks passed");

var gate = new CatalogLoadGate();
Check(gate.TryStart(0, out var delay) && delay == 0, "first session request admitted");
Check(!gate.TryStart(0, out delay) && delay == 500, "same tick flood rejected");
Check(!gate.TryStart(499, out delay) && delay == 1, "retry hint is remaining time");
Check(gate.TryStart(500, out delay) && delay == 0, "rejected requests do not extend cooldown");
Check(!gate.TryStart(499, out delay) && delay == 500, "regressing monotonic timestamp rejected");
Check(!gate.TryStart(-1, out delay), "invalid timestamp rejected");
Check(new CatalogLoadGate().TryStart(500, out delay), "different session independent");
int admitted = 0;
Parallel.For(0, 1000, i => { if (gate.TryStart(1000, out _)) System.Threading.Interlocked.Increment(ref admitted); });
Check(admitted == 1, "1000 concurrent same-tick requests admit exactly one");
Check(gate.TryStart(long.MaxValue, out delay) && !gate.TryStart(long.MaxValue, out delay) && delay == 500, "timestamp boundary cannot overflow window");
Console.WriteLine($"{checks} Auto Plus snapshot and throttle checks passed");

Check(KeyAccessRules.TryIdentity("123_0",out var vehicle,out var generation)&&vehicle==123&&generation==0,"exact issued key payload");
Check(KeyAccessRules.Matches("123_8",123,8),"current duplicate key succeeds");
Check(!KeyAccessRules.Matches("123_8",123,9),"lock revision invalidates duplicate");
Check(!KeyAccessRules.Matches("123_8",124,8),"other asset identity invalidates duplicate");
foreach(var token in new string[]{null,"","0_0","-1_0","12_-1","12_00","012_1","12_+1","12_1_2"," 12_1","12_1 ","12_2147483648","2147483648_0"})
    Check(!KeyAccessRules.TryIdentity(token,out _,out _),"malformed key cannot become a candidate: "+token);
Console.WriteLine($"{checks} Auto Plus exact key, native plate and throttle checks passed");
