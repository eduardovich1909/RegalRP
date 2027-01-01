using NeptuneEvo.Character;
using System.Text.Json;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);checks++;}
var fixtures=JsonSerializer.Deserialize<Fixture[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"zone-fixtures.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
var ids=SafeZoneGeometry.Ids();
Check(ids.Length==65&&ids.Distinct().Count()==65&&ids.Contains(83)&&!ids.Contains(2)&&!ids.Contains(56),"only distinct active declared polygons");
foreach(var p in fixtures)
{
    var actual=SafeZoneGeometry.Containing(p.X,p.Y,p.Z,p.Dimension);
    Check(actual.SequenceEqual(p.Ids),$"reference polygon membership at {p.X},{p.Y},{p.Z},dim{p.Dimension}: expected {string.Join(',',p.Ids)} got {string.Join(',',actual)}");
    Check(SafeZoneGeometry.Any(p.X,p.Y,p.Z,p.Dimension)==(p.Ids.Length>0),"Any agrees with reference");
    Check(ids.All(id=>SafeZoneGeometry.Contains(id,p.X,p.Y,p.Z,p.Dimension)==p.Ids.Contains(id)),"specific region agrees with reference");
}
// Use the original private polygons and exact Contains implementation as the
// independent, unindexed reference. No duplicate geometry math in this test.
var polygons=(Array)typeof(SafeZoneGeometry).GetField("Zones",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.GetValue(null)!;
var reference=polygons.Cast<object>().Select(p=>(
    Id:(int)p.GetType().GetField("Id")!.GetValue(p)!,
    Vertices:((double X,double Y,double Z)[])p.GetType().GetField("Vertices")!.GetValue(p)!,
    Height:(double)p.GetType().GetField("Height")!.GetValue(p)!,
    Contains:(Func<double,double,double,bool>)p.GetType().GetMethod("Contains")!.CreateDelegate(typeof(Func<double,double,double,bool>),p)
)).ToArray();
int[] Legacy(double x,double y,double z,uint dimension)=>dimension==0&&double.IsFinite(x)&&double.IsFinite(y)&&double.IsFinite(z)?
    reference.Where(p=>p.Contains(x,y,z)).Select(p=>p.Id).OrderBy(id=>id).ToArray():Array.Empty<int>();
void Equivalent(double x,double y,double z,uint dimension)
{
    var expected=Legacy(x,y,z,dimension);
    var actual=SafeZoneGeometry.Containing(x,y,z,dimension);
    Check(actual.SequenceEqual(expected),$"indexed membership agrees with exhaustive geometry at {x},{y},{z},dim{dimension}");
    Check(SafeZoneGeometry.Any(x,y,z,dimension)==(expected.Length>0),"indexed Any agrees with exhaustive geometry");
}
// Every vertex, near-neighbor at both ends of each axis, height variants,
// positive/negative cell borders, and a deterministic scatter covering the map.
foreach(var polygon in reference)
    foreach(var v in polygon.Vertices)
    {
        foreach(var x in new[]{Math.BitDecrement(v.X),v.X,Math.BitIncrement(v.X)})
            foreach(var y in new[]{Math.BitDecrement(v.Y),v.Y,Math.BitIncrement(v.Y)})
                Equivalent(x,y,v.Z-1.12,0);
        Equivalent(v.X,v.Y,v.Z-1.12+polygon.Height,0);
        Equivalent(v.X,v.Y,v.Z-1.12+polygon.Height+100,0);
        Equivalent(v.X,v.Y,v.Z-1.12,1);
    }
var rng=new Random(20270102);
var scatter=Enumerable.Range(0,10000).Select(_=>(X:rng.NextDouble()*12000-6000,Y:rng.NextDouble()*14000-5000,Z:rng.NextDouble()*400-100,Dimension:0u)).ToArray();
foreach(var p in scatter)Equivalent(p.X,p.Y,p.Z,p.Dimension);
for(int cell=-20;cell<=30;cell++)
{
    double boundary=cell*256.0;
    foreach(var p in fixtures.Where(p=>p.Dimension==0&&p.Ids.Length>0).Take(20))
    {
        foreach(var x in new[]{Math.BitDecrement(boundary),boundary,Math.BitIncrement(boundary)})
            Equivalent(x,p.Y,p.Z,0);
        foreach(var y in new[]{Math.BitDecrement(boundary),boundary,Math.BitIncrement(boundary)})
            Equivalent(p.X,y,p.Z,0);
    }
}
foreach(var extreme in new[]{double.MaxValue,double.MinValue,double.NaN,double.NegativeInfinity,double.PositiveInfinity})
{
    Equivalent(extreme,0,0,0);Equivalent(0,extreme,0,0);
    Equivalent(0,0,extreme,0);
}
// A valid position outside every zone is the common path. After warm-up it
// must return the shared empty array without the old LINQ closure/pipeline.
for(int i=0;i<1000;i++)SafeZoneGeometry.Containing(100000,100000,0,0);
long allocationStart=GC.GetAllocatedBytesForCurrentThread();
int emptyCount=0;
for(int i=0;i<10000;i++)emptyCount+=SafeZoneGeometry.Containing(100000,100000,0,0).Length;
long allocated=GC.GetAllocatedBytesForCurrentThread()-allocationStart;
Check(emptyCount==0&&allocated==0,$"empty membership should not allocate; observed {allocated} bytes");
if(args.Contains("--benchmark"))
{
    var active=fixtures.Where(f=>f.Dimension==0&&f.Ids.Length>0).ToArray();
    var city=Enumerable.Range(0,1000).Select(i=>{
        var p=active[i%active.Length];
        return (X:p.X,Y:p.Y,Z:p.Z,Dimension:p.Dimension);
    }).ToArray();
    void Measure(string name,(double X,double Y,double Z,uint Dimension)[] data)
    {
        (double Ms,long Bytes,long Checksum) Run(bool baseline)
        {
            long sum=0;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int loop=0;loop<50;loop++)
                foreach(var p in data)
                {
                    var memberships=baseline?Legacy(p.X,p.Y,p.Z,p.Dimension):SafeZoneGeometry.Containing(p.X,p.Y,p.Z,p.Dimension);
                    foreach(var id in memberships)sum+=id;
                }
            timer.Stop();
            return(timer.Elapsed.TotalMilliseconds,GC.GetAllocatedBytesForCurrentThread()-bytes,sum);
        }
        // Warm both JIT paths, then alternate measurement order.
        Run(true);Run(false);
        var before=new List<(double Ms,long Bytes,long Checksum)>();
        var after=new List<(double Ms,long Bytes,long Checksum)>();
        for(int repeat=0;repeat<3;repeat++)
        {
            if(repeat%2==0){before.Add(Run(true));after.Add(Run(false));}
            else{after.Add(Run(false));before.Add(Run(true));}
        }
        Check(before.Select(x=>x.Checksum).Concat(after.Select(x=>x.Checksum)).Distinct().Count()==1,"benchmark membership checksum");
        var b=before.OrderBy(x=>x.Ms).ElementAt(1);var a=after.OrderBy(x=>x.Ms).ElementAt(1);
        Console.WriteLine($"{name}: {data.Length*50:N0} queries, median legacy {b.Ms:F2}ms/{b.Bytes:N0}B, indexed {a.Ms:F2}ms/{a.Bytes:N0}B ({b.Ms/a.Ms:F2}x time ratio)");
    }
    Measure("dispersed",scatter.Take(1000).ToArray());
    Measure("zone-heavy",city);
}
Check(!SafeZoneGeometry.Any(double.NaN,0,0,0)&&!SafeZoneGeometry.Any(0,double.PositiveInfinity,0,0)&&!SafeZoneGeometry.Any(0,0,double.NegativeInfinity,0),"nonfinite rejected");
Check(!SafeZoneGeometry.Contains(56,300,-580,45,0),"inactive enum has no geometry");
var state=new SafeZoneState();var actor=new object();var disabled=new HashSet<int>();
void At(long now,int[] zones,bool war=false,bool eligible=true,object who=null)=>state.Observe(who??actor,now,zones,disabled,war,eligible);
At(0,new[]{5});Check(state.Present&&!state.Protected&&state.Entered.SequenceEqual(new[]{5}),"initial genuine entry");
for(int t=500;t<15000;t+=500){At(t,new[]{5});Check(!state.Protected&&state.Entered.Length==0,"no early grant or repeated quest entry");}
At(15000,new[]{5,74});Check(state.Protected&&state.Entered.SequenceEqual(new[]{74}),"15s genuine warmup, overlap enters once");
At(15500,new[]{74});Check(state.Present&&state.Protected&&state.Entered.Length==0,"exit one overlapping zone retains protection");
disabled.Add(74);At(16000,new[]{74});Check(!state.Present&&!state.Protected&&state.Entered.Length==0,"disable last zone immediately; physical membership retained");
At(16500,new[]{5,74});Check(state.Present&&!state.Protected&&state.Entered.SequenceEqual(new[]{5}),"other enabled zone resets warmup");
disabled.Remove(74);for(int t=17000;t<=31500;t+=500)At(t,new[]{5,74});
Check(state.Protected,"continuous enabled overlap warms up");
At(32000,new[]{5,74},war:true);Check(!state.Present&&!state.Protected&&state.Entered.Length==0,"war removes combat protection, no false re-entry");
At(32500,new[]{5,74});Check(state.Present&&!state.Protected,"war end starts fresh protection timer");
At(50000,new[]{5,74});Check(!state.Protected,"long sampling gap cannot skip warmup");
for(int t=50500;t<=65000;t+=500)At(t,new[]{5,74});
Check(state.Protected,"continuous sampling after gap");
At(65500,new[]{5,74},eligible:false);Check(state.Present&&!state.Protected,"admin/death eligibility separate from UI presence");
At(66000,new[]{5,74});Check(!state.Protected,"eligibility restoration warmup");
At(66500,Array.Empty<int>());Check(!state.Present&&!state.Protected,"exit all resets");
At(67000,new[]{5});Check(state.Entered.SequenceEqual(new[]{5})&&!state.Protected,"genuine re-entry quest once");
state.Published=true;state.PolicyVersion=99;At(67500,new[]{5},who:new object());Check(!state.Protected&&!state.Published&&state.PolicyVersion==-1&&state.Entered.SequenceEqual(new[]{5}),"exact replacement resets publication and clock");
At(68000,new[]{5});At(67000,new[]{5});Check(!state.Protected,"backward clock fails closed");
state.Observe(null,68500,new[]{5},disabled,false,true);Check(!state.Present&&!state.Protected,"invalid disconnected actor has no zones");
Console.WriteLine($"{checks} safe-zone geometry and continuity checks passed.");
sealed record Fixture(double X,double Y,double Z,uint Dimension,int[] Ids);
