using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use disposable localhost regal_exam_test, non-3306 only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
int checks=0;
void Check(bool v,string label){if(!v)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationCashStore.TryTransfer(StockMoneyDirection.Put,10,100,-100,25,out int cash,out int money,out ulong earned)&&cash==90&&money==-90&&earned==25,"existing negative legacy balance can be repaired by deposit");
Check(OrganizationCashStore.TryTransfer(StockMoneyDirection.Take,10,100,100,25,out cash,out money,out earned)&&cash==110&&money==90&&earned==35,"ordinary member withdrawal conserves virtual cash and earned");
Check(!OrganizationCashStore.TryTransfer(StockMoneyDirection.Take,10,100,-100,25,out _,out _,out _)&&!OrganizationCashStore.TryTransfer(StockMoneyDirection.Put,0,100,100,25,out _,out _,out _),"nonpositive amount and insolvent withdrawal rejected");
var cache=new FractionTreasuryState();
Check(cache.Initialize(100),"initialize actual org money");
using(var lease=cache.TryAcquire())
{
    Check(OrganizationCashStore.TryCredit(lease,50)&&lease.Current==150&&lease.Persisted==100,"family reward credited under authoritative lease");
    Check(!OrganizationCashStore.TryCredit(lease,-1)&&!OrganizationCashStore.TryCredit(lease,int.MaxValue)&&lease.Current==150,"negative or overflowing reward rejected");
}
Check(!cache.IsQuiet,"pending reward not quiet");
var queued=new OrganizationCashCredits();var queueState=new FractionTreasuryState();queueState.Initialize(10);
using(var held=new ManualResetEventSlim())using(var release=new ManualResetEventSlim())
{
    var worker=Task.Run(()=>{using var lease=queueState.TryAcquire();held.Set();release.Wait();});
    Check(held.Wait(10000)&&queued.Enqueue(20)&&queued.Enqueue(3)&&!queued.IsQuiet,"family reward retained during save contention");
    try{Check(queued.Drain(queueState).Count==0&&queueState.Balance==10&&!queued.IsQuiet,"contended writer cannot consume pending reward");}
    finally{release.Set();}
    await worker;
}
Check(queued.Drain(queueState).SequenceEqual(new[]{20,3})&&queueState.Balance==33&&queued.IsQuiet&&queued.Drain(queueState).Count==0,"each delayed reward applied exactly once");
using var db=new ServerBD("MainDB");
int id=Convert.ToInt32(db.InsertWithInt32Identity(new Organizations{OwnerUUID=1,Status=1,Money=100,IsOpen=1,OfficeUP=0}));
try
{
    Check(cache.TrySave((b,c)=>OrganizationCashStore.Save(db,id,b,c))&&cache.IsQuiet&&db.Organizations.Single(o=>o.Organization==id).Money==150,"actual exact reward CAS persisted");
    Check(!OrganizationCashStore.Save(db,id,100,999),"stale snapshot rejected");
    Check(OrganizationCashStore.SetStockOpen(db,id,1,true,false)&&!OrganizationCashStore.SetStockOpen(db,id,1,true,false)&&!OrganizationCashStore.SetStockOpen(db,id,2,false,true)&&OrganizationCashStore.SetStockOpen(db,id,1,false,true),"exact persisted close/reopen and owner CAS");
    using(var lease=cache.TryAcquire())Check(OrganizationCashStore.TryCredit(lease,20),"next reward pending");
    db.Organizations.Where(o=>o.Organization==id).Set(o=>o.Money,200).Update();
    Check(!cache.TrySave((b,c)=>OrganizationCashStore.Save(db,id,b,c))&&cache.Frozen&&db.Organizations.Single(o=>o.Organization==id).Money==200,"uncertain stale cache frozen without overwrite");

}
finally{db.Organizations.Where(o=>o.Organization==id).Delete();}

string tag="OC"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan) VALUES (@first,'User',1000,100,'','[]',0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string empty="[]",deps="{}",ranks=OrgVehicleGovSaleStore.DefaultRanksJson();
int org=Convert.ToInt32(db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+1,Status=1,Money=1000,IsOpen=1,OfficeUP=0,Ranks="-1",Departments=deps}));
db.Insert(new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now});
var q=new OrganizationCashSnapshot{Actor=actor,OrgId=org,OwnerUuid=actor+1,Rank=0,DepartmentId=0,DepartmentRank=0,OfficeUpgrade=0,Cash=1000,Money=1100,Earned=120,Login=login,Name=name,Access=empty,Lock=empty,Ranks=ranks,Departments=deps,Joined=now,Direction=StockMoneyDirection.Take,Open=true,StockEpoch=1};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fault";
int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money??-1;
ulong Earned()=>db.Characters.Single(c=>c.Uuid==actor).Earnedmoney??0;
int Money()=>db.Organizations.Single(o=>o.Organization==org).Money??-1;
bool Unchanged()=>Cash()==1000&&Earned()==100&&Money()==1000&&!db.GetTable<OrganizationCashReceipt>().Any(r=>r.Operation==token);
StockMoneyStatus Settle(out OrganizationCashReceipt r,int amount=100,int baseline=1000,Guid? key=null)=>OrganizationCashStore.Settle(db,q,key??op,amount,baseline,now,out r);
try
{
    Check(OrganizationCashStore.Valid(q)&&OrganizationCashStore.CheckWalletActor(db,q)&&Unchanged(),"ordinary member is eligible under existing family rule");
    var intents=new OrganizationCashIntentStore();var p=new object();var a=new object();var c=new object();var s=new object();var m=new object();var o=new object();var x=new object();
    var intent=intents.Issue(q,p,a,c,s,m,o,x,now);
    Check(intent!=null&&intent.Matches(q,p,a,c,s,m,o,x,now)&&!intent.Matches(q,p,a,c,s,m,o,new object(),now),"exact shape and session snapshot");
    q.OfficeUpgrade=1;Check(!intent.Matches(q,p,a,c,s,m,o,x,now),"office relocation invalidates draft");q.OfficeUpgrade=0;
    q.StockEpoch++;Check(!intent.Matches(q,p,a,c,s,m,o,x,now),"close/reopen invalidates draft");q.StockEpoch--;
    q.Direction=StockMoneyDirection.Put;Check(!intent.Matches(q,p,a,c,s,m,o,x,now),"direction immutable");q.Direction=StockMoneyDirection.Take;
    Check(intents.Take(actor,intent.Token,p,a,c,new object(),now)==null,"replacement session can't consume old token");
    var replacement=intents.Issue(q,p,a,c,s,m,o,x,now);intents.Cancel(actor,p,a,c,s,intent.Token);
    Check(intents.Take(actor,intent.Token,p,a,c,s,now)==null&&intents.Take(actor,replacement.Token,p,a,c,s,now)==replacement&&intents.Take(actor,replacement.Token,p,a,c,s,now)==null,"replacement and exact one use");
    intent=intents.Issue(q,p,a,c,s,m,o,x,now);Check(intents.Take(actor,intent.Token,p,a,c,s,now.AddMinutes(2))==null,"expired draft denied");
    q.Login+="X";Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"wrong account rejected");q.Login=login;
    db.Organizations.Where(z=>z.Organization==org).Set(z=>z.IsOpen,(sbyte?)0).Update();Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"closed stock rejects");db.Organizations.Where(z=>z.Organization==org).Set(z=>z.IsOpen,(sbyte?)1).Update();
    db.Organizations.Where(z=>z.Organization==org).Set(z=>z.OfficeUP,(sbyte?)1).Update();Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"stale office rejected");db.Organizations.Where(z=>z.Organization==org).Set(z=>z.OfficeUP,(sbyte?)0).Update();
    db.Orgranks.Where(z=>z.Uuid==actor).Set(z=>z.Rank,(sbyte?)1).Update();Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"stale role rejects without new rank rule");db.Orgranks.Where(z=>z.Uuid==actor).Set(z=>z.Rank,(sbyte?)0).Update();
    var duplicate=db.Orgranks.Single(z=>z.Uuid==actor);db.Insert(duplicate);Check(Settle(out _)==StockMoneyStatus.Rejected&&Unchanged(),"duplicate actor membership denied");db.Orgranks.Where(z=>z.Uuid==actor).Delete();db.Insert(duplicate);
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Orgranks.Where(z=>z.Uuid==actor).Set(z=>z.Id,org+1).Update();
        var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return OrganizationCashStore.Settle(conn,q,op,100,1000,now,out _);});
        await Task.Delay(50);tx.Commit();Check(await waiting==StockMoneyStatus.Rejected&&Unchanged(),"concurrent membership change wins");
        db.Orgranks.Where(z=>z.Uuid==actor).Set(z=>z.Id,org).Update();
    }
    q.Cash--;Check(Settle(out _)==StockMoneyStatus.ReloadRequired&&Unchanged(),"stale wallet");q.Cash++;
    q.Earned=99;Check(Settle(out _)==StockMoneyStatus.ReloadRequired&&Unchanged(),"stale earned");q.Earned=120;
    Check(Settle(out _,baseline:999)==StockMoneyStatus.TreasuryConflict&&Unchanged(),"stale org baseline");
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_cash_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test failure'");
    try{bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back cash, earned and treasury");}
    finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    Check(Settle(out var r)==StockMoneyStatus.Applied&&r!=null&&Cash()==1100&&Earned()==220&&Money()==1000,"one atomic withdrawal includes pending PayDay reward exactly");
    Check(OrganizationCashStore.HasPending(db,org,actor)&&!OrganizationCashStore.Save(db,org,1000,1234),"pending receipt blocks even exact save");
    q.Cash=1100;q.Earned=220;q.Money=1000;q.Direction=StockMoneyDirection.Put;
    Check(Settle(out _,key:Guid.NewGuid())==StockMoneyStatus.Rejected,"pending blocks repeat exchange");
    r.Amount++;Check(!OrganizationCashStore.MarkPublished(db,r),"wrong acknowledgment denied");r.Amount--;
    r.Created=r.Created.AddSeconds(1);Check(!OrganizationCashStore.MarkPublished(db,r),"stale receipt time denied");r.Created=r.Created.AddSeconds(-1);
    db.Characters.Where(z=>z.Uuid==actor).Set(z=>z.Money,1101).Update();Check(!OrganizationCashStore.Reconcile(db,r),"startup divergent durable wallet never acknowledged");db.Characters.Where(z=>z.Uuid==actor).Set(z=>z.Money,1100).Update();
    Check(OrganizationCashStore.Reconcile(db,r)&&!OrganizationCashStore.Reconcile(db,r)&&!OrganizationCashStore.HasPending(db,org,actor),"startup exact durable proof acknowledges once without mutation");
    Check(Settle(out _)==StockMoneyStatus.Rejected,"old receipt operation cannot replay");
    Check(Settle(out var put,key:Guid.NewGuid())==StockMoneyStatus.Applied&&Cash()==1000&&Earned()==220&&Money()==1100&&OrganizationCashStore.MarkPublished(db,put),"new deposit conserves cash and earned; ack once");
    Console.WriteLine($"{checks} organization cash checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationCashReceipt>().Where(r=>r.Actor==actor).Delete();db.Orgranks.Where(z=>z.Uuid==actor).Delete();db.Organizations.Where(z=>z.Organization==org).Delete();db.Accounts.Where(z=>z.Login==login).Delete();db.Characters.Where(z=>z.Uuid==actor).Delete();
}
