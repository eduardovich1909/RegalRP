using NeptuneEvo.World.Weather.Models;
using System.Text.Json;
static void Check(bool value,string label){if(!value)throw new Exception(label);}
static JsonElement Snapshot(WeatherSchedule s,DateTimeOffset now)=>JsonSerializer.SerializeToElement(s.Snapshot(now));
static JsonElement Today(WeatherSchedule s,DateTimeOffset now)=>Snapshot(s,now).GetProperty("days").EnumerateArray().First(x=>x.GetProperty("date").GetString()==s.Local(now).ToString("yyyy-MM-dd"));

var zone=TimeZoneInfo.CreateCustomTimeZone("Test+7",TimeSpan.FromHours(7),"Test+7","Test+7");
var start=new DateTimeOffset(2026,12,31,16,47,19,TimeSpan.Zero); // local 23:47
var schedule=new WeatherSchedule(start,zone,1,new Random(902));
Check(schedule.Local(schedule.Current.Start).Hour==23&&schedule.Local(schedule.Current.Start).Minute==30,"local 23:30 floor");
Check(schedule.Local(schedule.Next.Start).Day==1&&schedule.Local(schedule.Next.Start).Hour==0,"midnight date");
var projection=Snapshot(schedule,start);
Check(projection.GetProperty("days").GetArrayLength()==7,"seven server calendar summaries");
Check(projection.GetProperty("slots").GetArrayLength()==12,"bounded half-hour projection");
Check(!Today(schedule,start).GetProperty("complete").GetBoolean(),"startup mid-day is partial, no fake history");
foreach(var day in projection.GetProperty("days").EnumerateArray().Skip(1))
    Check(day.GetProperty("complete").GetBoolean()&&day.GetProperty("samples").GetInt32()==48,"complete future day");
Check(schedule.Slots.Zip(schedule.Slots.Skip(1),(a,b)=>b.Start-a.Start==WeatherSchedule.Interval&&WeatherSchedule.Allows(a.Id,b.Id)).All(x=>x),"exact existing weighted graph");
Check(schedule.Slots.All(s=>WeatherSchedule.ValidTemperature(s.Id,s.Temperature)),"temperatures from actual generated weather range");
var planned=schedule.Slots.Skip(1).ToList();
var next=schedule.Next;var nextTime=next.Start;
Check(!schedule.Advance(nextTime.AddMilliseconds(-1)),"no early advance");
Check(schedule.Advance(nextTime),"advance at actual half-hour");
Check(ReferenceEquals(schedule.Current,next),"same generated slot consumed by game");
Check(!schedule.Advance(nextTime.AddSeconds(1)),"duplicate polling does not regenerate");
Check(schedule.Slots.Take(planned.Count).SequenceEqual(planned),"future slots preserved on rolling horizon");
Check(Snapshot(schedule,nextTime).GetProperty("today").GetString()=="2027-01-01","date rollover exact");
Check(Today(schedule,nextTime).GetProperty("complete").GetBoolean(),"new day starts with complete schedule");
// Effective condition follows the game's nearer transition endpoint.
Check(schedule.EffectiveCondition(nextTime.AddMinutes(14))==schedule.Current.Id,"first half condition");
Check(schedule.EffectiveCondition(nextTime.AddMinutes(15))==schedule.Next.Id,"second half condition");
var beforeOverride=schedule.Slots.ToList();
Check(schedule.SetOverride(14),"valid admin override");
var custom=Snapshot(schedule,nextTime.AddMinutes(4));
Check(custom.GetProperty("overrideActive").GetBoolean(),"override exposed");
Check(custom.GetProperty("current").GetProperty("weatherId").GetInt32()==14,"actual custom condition");
Check(custom.GetProperty("current").GetProperty("temp").ValueKind==JsonValueKind.Null,"no invented admin temp");
Check(!Today(schedule,nextTime.AddMinutes(4)).GetProperty("complete").GetBoolean(),"interrupted slot partial");
Check(schedule.Slots.SequenceEqual(beforeOverride),"override doesn't reroll underlying forecast");
Check(schedule.SetOverride(-1),"restore scheduled weather");
Check(!schedule.SetOverride(99),"invalid override denied");
Check(schedule.Advance(nextTime.AddMinutes(91)),"late timer catches up");
Check(schedule.Current.Start==nextTime.AddMinutes(90),"skip to precise active slot");
Check(!Today(schedule,nextTime.AddMinutes(91)).GetProperty("complete").GetBoolean(),"skipped slots not treated as history");
var resetAt=nextTime.AddDays(10).AddMinutes(17);
Check(schedule.Advance(resetAt),"forward clock jump beyond horizon");
Check(!Today(schedule,resetAt).GetProperty("complete").GetBoolean(),"jump reset no fabricated observations");
Check(schedule.Advance(start),"backward jump resets timeline safely");
Check(schedule.Current.Start==schedule.Floor(start),"rollback current floor");
// Existing snow seed stays winter, not a fictional warm weather transition.
var snow=new WeatherSchedule(start,zone,13,new Random(1));
Check(snow.Slots.All(x=>x.Id==13&&WeatherSchedule.ValidTemperature(13,x.Temperature)),"configured winter preserved");
// Real zone DST: the UTC timeline remains monotonic while calendar day contains 46 or 50 samples.
var berlin=TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
var spring=new DateTimeOffset(2026,3,28,12,0,0,TimeSpan.Zero);
var springSchedule=new WeatherSchedule(spring,berlin,1,new Random(5));
var dst=Snapshot(springSchedule,spring).GetProperty("days").EnumerateArray().Single(x=>x.GetProperty("date").GetString()=="2026-03-29");
Check(dst.GetProperty("complete").GetBoolean()&&dst.GetProperty("samples").GetInt32()==46,"spring DST 46 slots");
var fall=new DateTimeOffset(2026,10,24,12,0,0,TimeSpan.Zero);
var fallSchedule=new WeatherSchedule(fall,berlin,1,new Random(5));
dst=Snapshot(fallSchedule,fall).GetProperty("days").EnumerateArray().Single(x=>x.GetProperty("date").GetString()=="2026-10-25");
Check(dst.GetProperty("complete").GetBoolean()&&dst.GetProperty("samples").GetInt32()==50,"fall DST 50 slots");
Console.WriteLine("PASS 7-day authoritative dated weather schedule: exact rolling intervals, existing transition/temperature ranges, UTC+7, DST, no fake past, admin override, missed polls and resets.");
