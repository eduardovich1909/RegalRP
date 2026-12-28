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
