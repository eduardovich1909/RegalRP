using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Put,10,100,-100,25,out int cash,out int treasury,out ulong earned)&&cash==90&&treasury==-90&&earned==25,"deposit preserves signed treasury and earned");
Check(FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Take,10,100,100,25,out cash,out treasury,out earned)&&cash==110&&treasury==90&&earned==35,"withdraw exactly increments earned");
Check(!FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Take,1,int.MaxValue,100,25,out _,out _,out _)&&
      !FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Take,1,100,100,ulong.MaxValue,out _,out _,out _)&&
      !FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Put,1,100,int.MaxValue,0,out _,out _,out _)&&
      !FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Take,0,100,100,0,out _,out _,out _)&&
      !FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Put,101,100,100,0,out _,out _,out _)&&
      !FactionStockMoneyStore.TryTransfer(StockMoneyDirection.Take,101,100,100,0,out _,out _,out _),"positive, available, checked bounds");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost non-3306.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="FSM"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan) VALUES (@first,'User',1000,100,'','[]',0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
const int fid=1;
string empty="[]",deps="{}",ranks="{\"1\":[],\"2\":[]}";
var oldFraction=db.Fractions.Single(f=>f.Id==fid);var oldRanks=db.Fractionranks.Where(r=>r.Fraction==fid).ToArray();
db.Fractions.Where(f=>f.Id==fid).Set(f=>f.Money,1000).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==fid).Delete();db.Insert(new Fractionranks{Fraction=fid,Rank=1,Name="Member",Access=empty});db.Insert(new Fractionranks{Fraction=fid,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=actor,Name=name,Id=fid,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
var authority=new FuelAuthoritySnapshot{Uuid=actor,Login=login,Name=name,FractionId=fid,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now};
var q=new StockMoneySnapshot{Authority=authority,Direction=StockMoneyDirection.Take,Cash=1000,Treasury=1100,Earned=120,StockEpoch=1,Open=true};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money??-1;
ulong Earned()=>db.Characters.Single(c=>c.Uuid==actor).Earnedmoney??0;
int Treasury()=>db.Fractions.Single(f=>f.Id==fid).Money;
bool Unchanged()=>Cash()==1000&&Earned()==100&&Treasury()==1000&&!db.GetTable<FactionStockMoneyReceipt>().Any(r=>r.Operation==token);
StockMoneyStatus Settle(out FactionStockMoneyReceipt receipt,int amount=100,int baseline=1000,Guid? operation=null)=>FactionStockMoneyStore.Settle(db,q,operation??op,amount,baseline,now,out receipt);
try
{
    Check(FactionStockMoneyStore.Valid(q)&&FactionStockMoneyStore.Same(q,q)&&Unchanged()&&FactionStockMoneyStore.CheckWalletActor(db,authority),"exact actor and leader fixture");
    authority.Rank=1;Check(!FactionStockMoneyStore.Valid(q),"ordinary rank not allowed to withdraw");
    q.Direction=StockMoneyDirection.Put;Check(FactionStockMoneyStore.Valid(q),"ordinary rank may deposit");q.Direction=StockMoneyDirection.Take;authority.Rank=2;
    authority.FractionId=6;Check(!FactionStockMoneyStore.CanTake(authority),"CITY leader no default withdrawal");
    authority.Access=$"[{(int)RankToAccess.TakeMoney}]";Check(FactionStockMoneyStore.CanTake(authority),"explicit personal grant permits withdrawal");
    authority.FractionId=fid;authority.Access=empty;
    var intents=new StockMoneyIntentStore();var p=new object();var a=new object();var c=new object();var s=new object();var m=new object();var f=new object();var x=new object();
    var intent=intents.Issue(q,p,a,c,s,m,f,x,now);
    Check(intent!=null&&intent.Matches(q,p,a,c,s,m,f,x,now)&&!intent.Matches(q,p,a,c,s,m,f,new object(),now),"exact shape and current snapshot");
    q.StockEpoch++;Check(!intent.Matches(q,p,a,c,s,m,f,x,now),"close/reopen epoch invalidates draft");q.StockEpoch--;
    q.Open=false;Check(!FactionStockMoneyStore.Valid(q)&&!intent.Matches(q,p,a,c,s,m,f,x,now),"closed stock rejects");q.Open=true;
    q.Direction=StockMoneyDirection.Put;Check(!intent.Matches(q,p,a,c,s,m,f,x,now),"direction cannot change");q.Direction=StockMoneyDirection.Take;
    Check(intents.Take(actor,intent.Token,p,a,c,new object(),now)==null,"replacement session cannot consume");
    var replacement=intents.Issue(q,p,a,c,s,m,f,x,now);
    intents.Cancel(actor,p,a,c,s,intent.Token);
    Check(intents.Take(actor,intent.Token,p,a,c,s,now)==null&&intents.Take(actor,replacement.Token,p,a,c,s,now)==replacement&&intents.Take(actor,replacement.Token,p,a,c,s,now)==null,"exact replacement and one use");
    intent=intents.Issue(q,p,a,c,s,m,f,x,now);Check(intents.Take(actor,intent.Token,p,a,c,s,now.AddMinutes(2))==null,"expired token");
    authority.Login+="X";Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"wrong account denied");authority.Login=login;
    db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"persisted rank revoke");db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();
        var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return FactionStockMoneyStore.Settle(conn,q,op,100,1000,now,out _);});
        await Task.Delay(50);tx.Commit();
        Check(await waiting==StockMoneyStatus.Rejected&&Unchanged(),"concurrent persisted rank revocation wins");
        db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
    }
    q.Cash=999;Check(Settle(out _)==StockMoneyStatus.ReloadRequired&&Unchanged(),"stale cash");q.Cash=1000;
    q.Earned=99;Check(Settle(out _)==StockMoneyStatus.ReloadRequired&&Unchanged(),"stale earned cannot lower DB");q.Earned=120;
    Check(Settle(out _,baseline:999)==StockMoneyStatus.TreasuryConflict&&Unchanged(),"stale treasury baseline");
    var pendingFuel=new GovernmentStationFuelReceipt{Operation=Guid.NewGuid().ToString("N"),Buyer=actor,BizId=0,FractionId=7,Plate=tag,Model="test",
        Price=1,Liters=1,FuelBefore=1,FuelAfter=2,BudgetBefore=10,BudgetAfter=9,DayKey=20261229,CityBefore=100,CityAfter=99,Created=now};
    db.Insert(pendingFuel);
    try{Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"outstanding native government receipt for actor blocks stock settlement");}
    finally{db.GetTable<GovernmentStationFuelReceipt>().Where(r=>r.Operation==pendingFuel.Operation).Delete();}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON fraction_stock_money_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced stock cash receipt failure'; END IF; END");
    try{bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt insertion failure rolls back both money and earned");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(j=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return FactionStockMoneyStore.Settle(conn,q,op,100,1000,now,out _);}catch(MySqlConnector.MySqlException){return StockMoneyStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return StockMoneyStatus.Rejected;}})));
    var paid=db.GetTable<FactionStockMoneyReceipt>().Single(r=>r.Operation==token);
    Check(race.Count(v=>v==StockMoneyStatus.Applied)==1&&Cash()==1100&&Earned()==220&&Treasury()==1000&&paid.DbEarnedBefore==100&&paid.EarnedBefore==120&&paid.TreasuryBefore==1100&&!paid.Published,"one commit includes authorized dirty earned and treasury");
    q.Cash=1100;q.Earned=220;q.Treasury=1000;
    Check(Settle(out _,operation:Guid.NewGuid())==StockMoneyStatus.Rejected&&FactionStockMoneyStore.HasPending(db,fid,actor+1)&&
        FractionTreasuryStore.HasPendingCashStock(db,6,actor)&&!FractionTreasuryStore.HasPendingCashStock(db,6,actor+1),"pending blocks exact affected scopes only");
    int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=name,Balance=700});
    db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Bank,bank).Update();
    try
    {
        Check(MayorTreasuryStore.PrepareBank(db,actor,bank,name,701,true)==MayorTreasuryStatus.ReloadRequired&&db.Money.Single(m=>m.Id==bank).Balance==700,
             "outstanding stock receipt blocks mayor dirty bank before mutation");
    }
    finally{db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Bank,0).Update();db.Money.Where(m=>m.Id==bank).Delete();}
    paid.EarnedAfter++;Check(!FactionStockMoneyStore.MarkPublished(db,paid),"wrong ACK rejected");paid.EarnedAfter--;
    Check(FactionStockMoneyStore.MarkPublished(db,paid)&&!FactionStockMoneyStore.MarkPublished(db,paid)&&Settle(out _)==StockMoneyStatus.Rejected,"exact ACK and replay reject");
    db.Fractions.Where(v=>v.Id==fid).Set(v=>v.Money,-5000).Update();db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();
    q.Direction=StockMoneyDirection.Put;q.Authority.Rank=1;q.Treasury=-5000;
    Check(Settle(out var deposit,amount:100,baseline:-5000,operation:Guid.NewGuid())==StockMoneyStatus.Applied&&deposit.TreasuryAfter==-4900&&Cash()==1000&&Earned()==220,"ordinary deposit into negative treasury, earned not duplicated");
    Check(FactionStockMoneyStore.MarkPublished(db,deposit),"deposit exact ACK");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<FactionStockMoneyReceipt>().Where(r=>r.Actor==actor).Delete();db.Fracranks.Where(r=>r.Uuid==actor).Delete();
    db.Fractionranks.Where(r=>r.Fraction==fid).Delete();foreach(var r in oldRanks)db.Insert(r);
    db.Fractions.Where(f=>f.Id==fid).Set(f=>f.Money,oldFraction.Money).Set(f=>f.Departments,oldFraction.Departments).Update();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} faction stock money checks passed");
