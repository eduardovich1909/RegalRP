using NeptuneEvo.BattlePass;
using NeptuneEvo.BattlePass.Models;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
BattlePassReward[] free={new(1,type:BattlePassRewardType.Money,count:100),new(4,type:BattlePassRewardType.Item,itemId:10,count:1,gender:BattlePassRewardGender.Man),new(4,type:BattlePassRewardType.Item,itemId:20,count:1,gender:BattlePassRewardGender.Woman)};
BattlePassReward[] premium={new(1,type:BattlePassRewardType.Donate,count:50),new(7,type:BattlePassRewardType.Vip,itemId:1,count:3)};
BattlePassTask[] definitions={new(9,"Задание",5,12,"Миссия","Условие",250)};
var bp=new BattlePassData{Lvl=3,Exp=16,Time=90,IsPremium=false,TookReward=new(){1},TasksDay=new(){new(){Index=9,Count=2}},TasksWeek=new(){new(){Index=9,Count=5,IsDone=true}}};
var mission=new MissionData{Select=9,Tasks=new(){new(){Index=9,Count=3}}};
var data=F2Snapshot.Build(99,SeasonId.Four,true,bp,mission,free,premium,definitions,50,8,180,2,2,_=>false);
Check(data.Actor==99&&data.Season==4&&data.Level==3&&data.Exp==16&&data.MaxExp==50&&data.MaxLevel==8&&data.Time==90&&data.BonusMinutes==180&&data.BonusExp==2,"authoritative scope and progress");
Check(data.Free.Length==2&&data.Free[0].Id==1&&data.Free[0].Claimed&&data.Free[1].Id==4&&data.Free[1].ItemId==10,"male variant and claimed by actual id");
Check(data.Premium.Length==2&&data.Premium[1].Id==7&&!data.Premium[0].Claimed&&!data.IsPremium,"premium track distinct even with sparse ids");
var female=F2Snapshot.Build(100,SeasonId.Four,false,bp,mission,free,premium,definitions,50,8,180,2,2,_=>true);
Check(female.Free[1].ItemId==20&&female.Actor==100,"female scope uses own variant");
Check(data.Day[0].Exp==12&&data.Day[0].Count==2&&!data.Day[0].Done&&data.Week[0].Done,"daily weekly real counts and XP");
Check(data.Missions[0].Exp==2&&data.Missions[0].Money==250&&!data.Missions[0].Available&&data.Missions[0].Selected&&female.Missions[0].Available,"mission actual XP and server eligibility");
bp.TookReward.Clear();free[0].Count=999;mission.Tasks[0].Count=0;
Check(data.Free[0].Claimed&&data.Free[0].Count==100&&data.Missions[0].Count==3,"snapshot does not retain mutable data references");
try{F2Snapshot.Build(99,SeasonId.Close,true,bp,mission,free,premium,definitions,50,8,180,2,2,_=>true);throw new Exception("closed season accepted");}catch(ArgumentException){Console.WriteLine("PASS closed season rejected");}
try{F2Snapshot.Build(99,SeasonId.Four,true,bp,mission,new[]{free[0],free[0]},premium,definitions,50,8,180,2,2,_=>true);throw new Exception("duplicate reward accepted");}catch(ArgumentException){Console.WriteLine("PASS ambiguous reward rejected");}
