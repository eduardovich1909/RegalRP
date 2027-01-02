using NeptuneEvo.Quests;
using NeptuneEvo.Character.Models;
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
QuestData Q(string actor, short line=7, bool active=true, sbyte stage=0) =>
    new QuestData{ActorName=actor,Line=line,Use=active,Stage=stage,Data="preserved",AutoId=42};
var admin = Q("npc_zdobich",7,true,2);
var target = Q("npc_zdobich",7,true,2);
var other = Q("npc_granny",5,true,0);
var rows=new List<QuestData>{target,other};
Check(ReferenceEquals(QuestSelection.FindActive(rows,"npc_zdobich"),target),"exact target row");
Check(QuestSelection.FindActive(rows,"NPC_zdobich")==null,"case mismatch");
Check(QuestSelection.FindActive(rows,"missing")==null,"unknown actor");
Check(QuestSelection.FindActive(rows,null)==null,"null actor");
Check(QuestSelection.FindActive(rows,"")==null,"empty actor");
foreach(var actor in new[]{"npc_a'b","npc_a b","npc_a\n","npc_a;","npc_а",new string('a',43)})
    Check(QuestSelection.FindActive(new[]{Q(actor)},actor)==null,"invalid stored or incoming actor");
Check(QuestSelection.FindActive(new[]{target,Q("npc_zdobich",7,false)},"npc_zdobich")==null,"duplicate actor incl inactive");
Check(QuestSelection.FindActive(new[]{Q("npc_zdobich",7,false)},"npc_zdobich")==null,"inactive");
Check(QuestSelection.FindActive(new[]{Q("npc_zdobich",-1)},"npc_zdobich")==null,"finished");
Check(QuestSelection.FindActive(new[]{Q("npc_zdobich",35)},"npc_zdobich")==null,"starter end");
Check(QuestSelection.Normalize(rows,"npc_granny")=="npc_granny","valid prior pin");
Check(QuestSelection.Normalize(rows,"")==string.Empty,"explicit unpin must survive refresh and reconnect");
Check(QuestSelection.Normalize(rows,"npc_a'b")=="npc_zdobich","invalid prior pin repairs to active");
Check(QuestSelection.Normalize(new[]{Q("npc_zdobich",7,false),other},"npc_zdobich")=="npc_granny","inactive prior pin repairs");
Check(QuestSelection.Normalize(new[]{Q("npc_zdobich",7),Q("npc_zdobich",7),other},"npc_zdobich")=="npc_granny","duplicate actor not fallback");
Check(QuestSelection.Normalize(Array.Empty<QuestData>(),"npc_zdobich")==string.Empty,"empty list no fake pin");
Check(QuestSelection.TryMarkComplete(rows,"npc_zdobich"),"target selected quest marked");
Check(target.Status==1&&target.Complete&&target.Stage==2&&target.Line==7&&target.Data=="preserved"&&target.AutoId==42,"preserve exact target progress and metadata");
Check(admin.Status==0&&!admin.Complete&&admin.Stage==2&&!other.Complete&&other.Stage==0,"administrator and other rows unchanged");
Check(!QuestSelection.TryMarkComplete(rows,"npc_zdobich"),"already complete no repeat");
foreach(short line in new short[]{0,3,34,35,-1,12}) {
   var q=Q("npc_zdobich",line);
   Check(!QuestSelection.TryMarkComplete(new[]{q},q.ActorName)&&!q.Complete&&q.Status==0,"informational, retired or unknown starter line safely refused");
}
var initial=Q("npc_zdobich",2);
Check(QuestSelection.TryMarkComplete(new[]{initial},initial.ActorName)&&initial.Stage==1&&initial.Complete,"accepted reward stage can be marked");
Check(QuestSelection.TryMarkComplete(rows,"npc_granny")&&other.Complete&&other.Stage==1,"other active actor retains existing skip");
Console.WriteLine($"{count} quest selection and exact admin target checks passed.");
int acceptanceChecks=0;
void AcceptCheck(bool ok,string name){if(!ok)throw new Exception(name);acceptanceChecks++;}
var time=new DateTime(2026,12,31,3,0,0);
foreach(short line in new short[]{2,7,8,9,10,11,20,21,23,24,25,26,28,29,30,31,33})
foreach(bool complete in new[]{false,true}) {
    var q=Q("npc_zdobich",line,true,2); q.Time=time; q.Complete=complete;
    var list=new[]{q,Q("npc_other",4)};
    AcceptCheck(ReferenceEquals(QuestSelection.TryAcceptStarter(list,line,time,0,complete),q),"exact starter accepted");
    AcceptCheck(q.Status==1&&q.Complete==complete&&q.Stage==2&&q.Data=="preserved"&&q.AutoId==42&&q.Line==line,"completion, progress and metadata preserved");
    AcceptCheck(QuestSelection.TryAcceptStarter(list,line,time,0,complete)==null,"replay rejected");
    AcceptCheck(QuestSelection.MatchesStarterSnapshot(list,q,line,time,1,complete),"same accepted row matches");
    AcceptCheck(!QuestSelection.MatchesStarterSnapshot(new[]{Q("npc_zdobich",line)},q,line,time,1,complete),"replacement row rejected");
    AcceptCheck(!QuestSelection.MatchesStarterSnapshot(list,q,line,time.AddTicks(1),1,complete),"stale time rejected");
}
var stale=Q("npc_zdobich",11);stale.Time=time;stale.Complete=true;
AcceptCheck(QuestSelection.TryAcceptStarter(new[]{stale},11,time,0,false)==null&&stale.Status==0&&stale.Complete,"stale displayed completion denied");
AcceptCheck(QuestSelection.TryAcceptStarter(new[]{stale,Q("npc_zdobich",11,false)},11,time,0,true)==null,"duplicate row denied");
AcceptCheck(QuestSelection.TryAcceptStarter(new[]{stale},11,time.AddTicks(1),0,true)==null,"stale quest time denied");
stale.Use=false;
AcceptCheck(QuestSelection.TryAcceptStarter(new[]{stale},11,time,0,true)==null,"inactive row denied");
foreach(short line in new short[]{0,3,12,34,35,-1}){
    var q=Q("npc_zdobich",line);q.Time=time;
    AcceptCheck(QuestSelection.TryAcceptStarter(new[]{q},line,time,0,false)==null,"not a reward line");
}
Console.WriteLine($"{acceptanceChecks} exact starter acceptance and deferred row checks passed.");
int earningsChecks=0;
void EarnCheck(bool ok,string name){if(!ok)throw new Exception(name);earningsChecks++;}
QuestData EarnRow(string data="0",bool accepted=true) {
    var q=Q("npc_zdobich",11);q.Data=data;q.Status=(sbyte)(accepted?1:0);q.Time=time;return q;
}
var earning=EarnRow("400",false);
EarnCheck(ReferenceEquals(QuestSelection.TryRecordStarterEarnings(new[]{earning},450),earning),"saved 400 plus paid 450 completes even after reconnect");
EarnCheck(earning.Data=="500"&&earning.Complete&&earning.Stage==1&&earning.Status==0&&earning.Time==time&&earning.AutoId==42,"bounded completed progress before acceptance preserves metadata");
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},100)==null,"completed row cannot credit twice");
earning=EarnRow("125");earning.Stage=2;
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},150)!=null&&earning.Data=="275"&&!earning.Complete&&earning.Stage==2,"partial earns from persisted data, no stage regression");
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},225)!=null&&earning.Data=="500"&&earning.Stage==2&&earning.Complete,"exact threshold preserves higher stage");
earning=EarnRow("499");
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},int.MaxValue)!=null&&earning.Data=="500"&&earning.Complete,"no addition overflow");
foreach(var data in new[]{"-1","bad","",null,"2147483648"}) {
    var e=EarnRow(data);
    EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{e},1)==null&&e.Data==data&&!e.Complete,"invalid persisted progress not overwritten");
}
foreach(var amount in new[]{0,-1,int.MinValue}) {
    var e=EarnRow("399");
    EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{e},amount)==null&&e.Data=="399"&&!e.Complete,"nonpositive payment denied");
}
earning=EarnRow("400");earning.Use=false;
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},100)==null&&earning.Data=="400","inactive row denied");
earning.Use=true;
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning,EarnRow("0")},100)==null&&earning.Data=="400","duplicate row denied");
earning.Line=10;
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},100)==null&&earning.Data=="400","other quest line denied");
earning.Line=11;earning.Status=2;
EarnCheck(QuestSelection.TryRecordStarterEarnings(new[]{earning},100)==null&&earning.Data=="400","unknown acceptance state denied");
Console.WriteLine($"{earningsChecks} persisted starter earnings checks passed.");
