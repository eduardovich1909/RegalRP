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
Check(data.Day[0].Name=="Миссия"&&data.Week[0].Name=="Миссия"&&data.Day[0].Text=="Задание","timed tasks use existing catalogue names and actual conditions");
Check(data.Missions[0].Exp==2&&data.Missions[0].Money==250&&!data.Missions[0].Available&&data.Missions[0].Selected&&female.Missions[0].Available,"mission actual XP and server eligibility");
bp.TookReward.Clear();free[0].Count=999;mission.Tasks[0].Count=0;
Check(data.Free[0].Claimed&&data.Free[0].Count==100&&data.Missions[0].Count==3,"snapshot does not retain mutable data references");
try{F2Snapshot.Build(99,SeasonId.Close,true,bp,mission,free,premium,definitions,50,8,180,2,2,_=>true);throw new Exception("closed season accepted");}catch(ArgumentException){Console.WriteLine("PASS closed season rejected");}
try{F2Snapshot.Build(99,SeasonId.Four,true,bp,mission,new[]{free[0],free[0]},premium,definitions,50,8,180,2,2,_=>true);throw new Exception("duplicate reward accepted");}catch(ArgumentException){Console.WriteLine("PASS ambiguous reward rejected");}

var missionCatalog = new BattlePassTask[]{
    new(1,"a",1,2,diff:BattlePassRewardDiff.Easy),
    new(2,"b",1,2,diff:BattlePassRewardDiff.Easy),
    new(3,"c",1,2,diff:BattlePassRewardDiff.Medium),
    new(4,"d",1,2,diff:BattlePassRewardDiff.Hard)
};
var slots=new Dictionary<int,BattlePassRewardDiff>{{0,BattlePassRewardDiff.Easy},{1,BattlePassRewardDiff.Medium},{2,BattlePassRewardDiff.Hard}};
var chosen=MissionSelection.Draw(missionCatalog,new[]{1},3,slots,new Random(42));
Check(chosen.SequenceEqual(new[]{2,3,4}),"mission draw honors exact slot difficulty and existing exclusions");
Check(MissionSelection.Draw(missionCatalog,new[]{1,2},3,slots,new Random(42)).Count==0,"exhausted difficulty returns no partial chain");
Check(MissionSelection.Draw(missionCatalog,new[]{1,2},3,null,new Random(42)).Count==0,"exhausted daily/weekly returns no partial rotation");
Check(MissionSelection.Draw(missionCatalog,new int[0],3,new Dictionary<int,BattlePassRewardDiff>{{0,BattlePassRewardDiff.Easy}},new Random(42)).Count==0,"missing difficulty slot rejected");
Check(MissionSelection.Draw(missionCatalog.Concat(new[]{missionCatalog[0]}),new int[0],3,null,new Random(42)).Count==0,"ambiguous duplicate catalog rejected");
var old=new MissionData{Select=-1,Tasks=new(){new(){Index=99,IsDone=true,IsReward=true}}};
var original=old.Tasks;
var charges=0;
Check(!MissionSelection.TryReplace(old,new List<int>(),3,()=>{charges++;return true;})&&charges==0&&ReferenceEquals(old.Tasks,original),"invalid refresh never charges or destroys completed missions");
Check(!MissionSelection.TryReplace(old,chosen,3,()=>{charges++;return false;})&&charges==1&&ReferenceEquals(old.Tasks,original)&&old.Select==-1,"rejected debit leaves mission graph unchanged");
Check(MissionSelection.TryReplace(old,chosen,3,()=>{charges++;return true;})&&charges==2&&old.Select==2&&old.Tasks.Select(x=>x.Index).SequenceEqual(chosen)&&old.Tasks.All(x=>!x.IsDone&&!x.IsReward&&x.Count==0),"accepted refresh charges once and installs full graph");
Check(!MissionSelection.TryReplace(old,new List<int>{2,2,4},3,()=>{charges++;return true;})&&charges==2,"duplicate replacement never charges");

var offers=new List<BattlePassBuyLvl>{new(1600,1),new(6666,5),new(29999,25)};
Check(!BattlePassPurchase.TryGetOffer(offers,-1,out _)&&!BattlePassPurchase.TryGetOffer(offers,int.MaxValue,out _)&&!BattlePassPurchase.TryGetOffer(offers,3,out _),"invalid RPC offer index rejected");
Check(BattlePassPurchase.TryGetOffer(offers,1,out var purchase)&&purchase.Lvl==5&&purchase.PriceRB==6666,"authoritative existing offer selected");
var purchaseData=new BattlePassData{Lvl=3,Exp=17,TasksDay=new(){new(){Index=7}},TasksWeek=new(){new(){Index=8}}};
var debitAttempts=0;
Check(!BattlePassPurchase.TryBuyLevels(purchaseData,purchase,10,x=>{debitAttempts++;return false;},out _)&&debitAttempts==1&&purchaseData.Lvl==3&&purchaseData.Exp==17&&purchaseData.TasksDay.Count==1,"failed level debit leaves progress intact");
Check(BattlePassPurchase.TryBuyLevels(purchaseData,purchase,10,x=>{debitAttempts++;return x==6666;},out var granted)&&granted==5&&purchaseData.Lvl==8&&purchaseData.Exp==17&&debitAttempts==2,"successful level debit grants exact five levels once");
Check(BattlePassPurchase.TryBuyLevels(purchaseData,offers[1],10,x=>{debitAttempts++;return x==6666;},out granted)&&granted==2&&purchaseData.Lvl==10&&purchaseData.Exp==0&&purchaseData.TasksDay.Count==0&&purchaseData.TasksWeek.Count==0,"maximum level uses existing capped pack rule and clears timed tasks");
Check(!BattlePassPurchase.TryBuyLevels(purchaseData,offers[0],10,x=>{debitAttempts++;return true;},out _)&&debitAttempts==3,"max level rejected before debit");
Check(!BattlePassPurchase.TryBuyLevels(new BattlePassData(),new BattlePassBuyLvl(-1,5),10,x=>{debitAttempts++;return true;},out _)&&debitAttempts==3,"malformed price never debited");
var premiumData=new BattlePassData();
Check(!BattlePassPurchase.TryUnlockPremium(premiumData,()=>{debitAttempts++;return false;})&&!premiumData.IsPremium&&debitAttempts==4,"failed premium debit leaves entitlement locked");
Check(BattlePassPurchase.TryUnlockPremium(premiumData,()=>{debitAttempts++;return true;})&&premiumData.IsPremium&&debitAttempts==5,"successful premium debit unlocks once");
Check(!BattlePassPurchase.TryUnlockPremium(premiumData,()=>{debitAttempts++;return true;})&&debitAttempts==5,"duplicate premium request does not debit again");
var raceData=new BattlePassData();int raceDebits=0,raceSuccess=0;
Parallel.For(0,100,_=>{if(BattlePassPurchase.TryUnlockPremium(raceData,()=>{Interlocked.Increment(ref raceDebits);return true;}))Interlocked.Increment(ref raceSuccess);});
Check(raceData.IsPremium&&raceDebits==1&&raceSuccess==1,"parallel premium requests accept exactly one debit");

var access=new F2ClaimScope();
var token=access.Issue(77,4,1000);
Check(!access.Consume(token,78,4,1100)&&!access.Consume(token,77,5,1100),"claim token scoped to actor and season");
Check(access.Consume(token,77,4,1100)&&!access.Consume(token,77,4,1101),"claim token is single use");
var expired=access.Issue(77,4,2000);
Check(!access.Consume(expired,77,4,48000),"expired claim token rejected");
var stale=access.Issue(77,4,50000);var fresh=access.Issue(77,4,50001);
Check(!access.Consume(stale,77,4,50002)&&access.Consume(fresh,77,4,50002),"new snapshot invalidates previous token");
var closed=access.Issue(77,4,51000);access.Clear();
Check(!access.Consume(closed,77,4,51001),"cleared scope cannot be reused");
var concurrent=access.Issue(77,4,52000);int accepted=0;
Parallel.For(0,32,_=>{if(access.Consume(concurrent,77,4,52001))Interlocked.Increment(ref accepted);});
Check(accepted==1,"only one concurrent token consume succeeds");
