using NeptuneEvo.Events;
using System.Text.Json;
static void Check(bool value,string label){ if(!value)throw new Exception(label); }
for(int today=0;today<7;today++)
{
    for(int slot=-1;slot<15;slot++)
    {
        bool expected=slot==today||slot==7;
        Check(DailyRewardCalendarRules.CanClaim(slot,today,false,360,4200,360,4200)==expected,$"slot {slot} today {today}");
        Check(!DailyRewardCalendarRules.CanClaim(slot,today,true,360,4200,360,4200),"already received");
    }
}
Check(!DailyRewardCalendarRules.CanClaim(7,3,false,360,4199,360,4200),"weekly requires weekly time");
Check(DailyRewardCalendarRules.CanClaim(7,3,false,0,4200,360,4200),"weekly does not require six hours today");
Check(!DailyRewardCalendarRules.CanClaim(3,3,false,359,4200,360,4200),"daily requires daily time");
Check(DailyRewardCalendarRules.Status(2,3,false,360,0,360,4200)==3,"missed day");
Check(DailyRewardCalendarRules.Status(4,3,false,360,0,360,4200)==0,"future locked");
Check(DailyRewardCalendarRules.DateForSlot(new DateTime(2026,12,31),3,0)=="2026-12-28","monday date");
Check(DailyRewardCalendarRules.DateForSlot(new DateTime(2026,12,31),3,6)=="2027-01-03","cross-year sunday");
for(int status=0;status<=4;status++){
    var row=DailyRewardCalendarRules.Project(3,status,307,"2026-12-31",360,"SECRET-DESC",3,123,"SECRET-DATA","SECRET-IMG");
    Check(row.Count==10,"fixed shape");
    string json=JsonSerializer.Serialize(row);
    Check(json.Contains("SECRET-DESC")== (status==1),"description hidden");
    Check(json.Contains("SECRET-DATA")== (status==1),"data hidden");
    Check(json.Contains("SECRET-IMG")== (status==1),"art hidden");
    Check((row[3]!=null)==(status==1),"item ID hidden");
}
var nearMidnight = new DateTime(2026, 12, 31, 23, 59, 59, 250);
Check(DailyRewardCalendarRules.SnapshotLifetimeMs(nearMidnight)==750,"lease bounded by local server midnight");
Check(DailyRewardCalendarRules.SnapshotLifetimeMs(new DateTime(2027,1,1))==90000,"lease bounded even far from midnight");
Check(DailyRewardCalendarRules.ScopeMatches(77,53,nearMidnight,77,53,"2026-12-31"),"matching actor and calendar day");
Check(!DailyRewardCalendarRules.ScopeMatches(77,53,nearMidnight,88,53,"2026-12-31"),"other actor rejected");
Check(!DailyRewardCalendarRules.ScopeMatches(77,53,nearMidnight,77,52,"2026-12-31"),"other week rejected");
Check(!DailyRewardCalendarRules.ScopeMatches(77,53,nearMidnight.AddSeconds(1),77,53,"2026-12-31"),"midnight invalidates even if week matches");
Check(!DailyRewardCalendarRules.ScopeMatches(77,1,new DateTime(2027,1,1),77,1,"2026-01-01"),"same week number in another year rejected");
Console.WriteLine("PASS server calendar claim bounds, actual daily/weekly times, year transition, and wire redaction.");
