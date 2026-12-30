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
