using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Take,999999,999999,1,999999,out int b,out int c)&&b==1000000&&c==0,"exact original per-withdrawal limit");
Check(!MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Take,1000000,999999,1,1000000,out _,out _)&&!MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Take,1,999999,1,-1,out _,out _),"withdraw cap and negative city reject");
Check(MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Put,1000000,999999,1000000,-2000000,out b,out c)&&b==0&&c==-1000000,"unlimited put preserves signed treasury debt");
Check(!MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Take,1,999999,int.MaxValue,5,out _,out _)&&!MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Put,1,999999,5,int.MaxValue,out _,out _)&&
    !MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Put,-1,999999,5,5,out _,out _)&&!MayorTreasuryStore.TryTransfer(MayorTreasuryDirection.Put,6,999999,5,5,out _,out _),"positive and checked balance bounds");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="MT"+Guid.NewGuid().ToString("N")[..8],login=tag+"mayor",name=tag+"_User";
var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',7,'','[]',0)",new DataParameter("first",tag));int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=name,Balance=1000});
db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Bank,bank).Update();
string empty="[]",deps="{}",ranks="{\"1\":[],\"2\":[]}";
var oldFraction=db.Fractions.Single(f=>f.Id==6);var oldRanks=db.Fractionranks.Where(r=>r.Fraction==6).ToArray();
db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,1000).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==6).Delete();
db.Insert(new Fractionranks{Fraction=6,Rank=1,Name="Member",Access=empty});db.Insert(new Fractionranks{Fraction=6,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=actor,Name=name,Id=6,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
var authority=new FuelAuthoritySnapshot{Uuid=actor,Login=login,Name=name,FractionId=6,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now};
var q=new MayorTreasurySnapshot{Authority=authority,Direction=MayorTreasuryDirection.Take,BankId=bank,BankBefore=1000,CityCurrent=1100,TakeLimit=999999};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Bank()=>db.Money.Single(m=>m.Id==bank).Balance;
int City()=>db.Fractions.Single(f=>f.Id==6).Money;
bool Unchanged()=>Bank()==1000&&City()==1000&&db.Characters.Single(c=>c.Uuid==actor).Money==7&&!db.GetTable<MayorTreasuryReceipt>().Any(r=>r.Operation==token);
MayorTreasuryStatus Settle(out MayorTreasuryReceipt receipt,int amount=100,int baseline=1000,Guid? operation=null)=>MayorTreasuryStore.Settle(db,q,operation??op,amount,baseline,now,out receipt);
try
{
    Check(MayorTreasuryStore.Valid(q)&&MayorTreasuryStore.Same(q,q)&&Unchanged(),"exact mayor fixture");
    Check(MayorTreasuryStore.PrepareBank(db,actor,bank,name,999,false)==MayorTreasuryStatus.ReloadRequired&&Unchanged(),"clean stale bank snapshot cannot overwrite durable balance");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,990).Update();
    Check(MayorTreasuryStore.PrepareBank(db,actor,bank,name,1000,true)==MayorTreasuryStatus.Applied&&Unchanged(),"dirty prior exact-owner bank snapshot flushed without new transfer");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,name+"X").Update();
    Check(MayorTreasuryStore.PrepareBank(db,actor,bank,name,1000,true)==MayorTreasuryStatus.ReloadRequired&&Bank()==1000,"dirty bank with foreign holder cannot be overwritten");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,name).Update();

    var intents=new MayorTreasuryIntentStore();var p=new object();var acc=new object();var ch=new object();var ses=new object();var mem=new object();var fac=new object();var bk=new object();
    var i=intents.Issue(q,p,acc,ch,ses,mem,fac,bk,now);
    Check(i!=null&&i.Matches(q,p,acc,ch,ses,mem,fac,bk,now)&&!i.Matches(q,p,acc,ch,ses,mem,fac,new object(),now),"exact bank object and actor-bound draft");
    q.Direction=MayorTreasuryDirection.Put;Check(!i.Matches(q,p,acc,ch,ses,mem,fac,bk,now),"direction cannot be changed");q.Direction=MayorTreasuryDirection.Take;
    q.TakeLimit--;Check(!i.Matches(q,p,acc,ch,ses,mem,fac,bk,now),"stale limit draft rejected");q.TakeLimit++;
    q.BankBefore++;Check(!i.Matches(q,p,acc,ch,ses,mem,fac,bk,now),"stale bank draft rejected");q.BankBefore--;
    q.CityCurrent++;Check(!i.Matches(q,p,acc,ch,ses,mem,fac,bk,now),"stale city draft rejected");q.CityCurrent--;
    Check(intents.Take(actor,i.Token,p,acc,ch,new object(),now)==null&&intents.Take(actor,Guid.NewGuid(),p,acc,ch,ses,now)==null,"wrong token/session does not consume");
    var replacement=intents.Issue(q,p,acc,ch,ses,mem,fac,bk,now);
    Check(intents.Take(actor,i.Token,p,acc,ch,ses,now)==null&&intents.Take(actor,replacement.Token,p,acc,ch,ses,now)==replacement&&intents.Take(actor,replacement.Token,p,acc,ch,ses,now)==null,"replacement and single use");
    i=intents.Issue(q,p,acc,ch,ses,mem,fac,bk,now);Check(intents.Take(actor,i.Token,p,acc,ch,ses,now.AddMinutes(2))==null,"expiry");
    Check(Settle(out _,amount:1101)==MayorTreasuryStatus.Rejected&&Settle(out _,amount:0)==MayorTreasuryStatus.Rejected&&Unchanged(),"insufficient treasury and zero reject");
    q.Authority.Rank=1;Check(Settle(out _)==MayorTreasuryStatus.Rejected&&Unchanged(),"ordinary CITY rank denied");q.Authority.Rank=2;
    db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();Check(Settle(out _)==MayorTreasuryStatus.Rejected&&Unchanged(),"persisted mayor role revoked");db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();
        var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return MayorTreasuryStore.Settle(conn,q,op,100,1000,now,out _);});
        await Task.Delay(50);tx.Commit();
        Check(await waiting==MayorTreasuryStatus.Rejected&&Unchanged(),"concurrent persisted mayor role revocation wins");
        db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
    }
    q.Authority.Login+="X";Check(Settle(out _)==MayorTreasuryStatus.Rejected&&Unchanged(),"wrong account cannot move treasury");q.Authority.Login=login;
    q.Authority.RankAccess="{\"1\":[],\"2\":[1]}";Check(Settle(out _)==MayorTreasuryStatus.Rejected&&Unchanged(),"stale exact rank permission map rejected");q.Authority.RankAccess=ranks;
    q.BankBefore=999;Check(Settle(out _)==MayorTreasuryStatus.ReloadRequired&&Unchanged(),"stale bank exact balance");q.BankBefore=1000;
    Check(Settle(out _,baseline:999)==MayorTreasuryStatus.ReloadRequired&&Unchanged(),"stale persisted city baseline");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,name+"X").Update();Check(Settle(out _)==MayorTreasuryStatus.Rejected&&City()==1000,"wrong persisted bank holder denied");db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,name).Update();
    db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Bank,0).Update();Check(Settle(out _)==MayorTreasuryStatus.Rejected&&Unchanged(),"wrong bank link denied");db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Bank,bank).Update();
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON mayor_treasury_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced mayor treasury receipt failure'; END IF; END");
    try{bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back bank and treasury");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(j=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return MayorTreasuryStore.Settle(conn,q,op,100,1000,now,out _);}catch(MySqlConnector.MySqlException){return MayorTreasuryStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return MayorTreasuryStatus.Rejected;}})));
    var paid=db.GetTable<MayorTreasuryReceipt>().Single(r=>r.Operation==token);
    Check(race.Count(x=>x==MayorTreasuryStatus.Applied)==1&&Bank()==1100&&City()==1000&&paid.CityPersistedBefore==1000&&paid.CityBefore==1100&&
        paid.CityAfter==1000&&!paid.Published&&db.Characters.Single(c=>c.Uuid==actor).Money==7,"one exact withdrawal includes pending city balance, cash unchanged");
    q.BankBefore=1100;q.CityCurrent=1000;
    Check(Settle(out _,operation:Guid.NewGuid())==MayorTreasuryStatus.Rejected,"pending receipt prevents another withdrawal");
    Check(MayorTreasuryStore.PrepareBank(db,actor,bank,name,999,true)==MayorTreasuryStatus.ReloadRequired&&Bank()==1100,"pending receipt blocks stale dirty cache flush");

    paid.BankAfter++;Check(!MayorTreasuryStore.MarkPublished(db,paid),"wrong cache ack rejected");paid.BankAfter--;
    Check(MayorTreasuryStore.MarkPublished(db,paid)&&!MayorTreasuryStore.MarkPublished(db,paid)&&Settle(out _,operation:op)==MayorTreasuryStatus.Rejected,"exact ack and old replay rejected");
    db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,-5000).Update();q.CityCurrent=-5000;q.Direction=MayorTreasuryDirection.Put;q.TakeLimit=10;
    Check(Settle(out var deposit,amount:1000,baseline:-5000,operation:Guid.NewGuid())==MayorTreasuryStatus.Applied&&deposit.CityAfter==-4000&&Bank()==100&&City()==-4000&&
        db.Characters.Single(c=>c.Uuid==actor).Money==7,"deposit bypasses withdrawal limit and repays signed city debt");
    Check(MayorTreasuryStore.MarkPublished(db,deposit),"deposit ack");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<MayorTreasuryReceipt>().Where(r=>r.Actor==actor).Delete();db.Fracranks.Where(r=>r.Uuid==actor).Delete();
    db.Fractionranks.Where(r=>r.Fraction==6).Delete();foreach(var r in oldRanks)db.Insert(r);
    db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,oldFraction.Money).Set(f=>f.Departments,oldFraction.Departments).Update();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();db.Money.Where(m=>m.Id==bank).Delete();
}
Console.WriteLine($"{checks} mayor treasury checks passed");
