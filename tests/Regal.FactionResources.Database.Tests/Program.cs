using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int tests=0;
void Check(bool pass,string name){if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);tests++;}
var s=new FractionResourceSnapshot(100,10,5);
var state=new FractionResourceState();
Check(!state.IsQuiet&&state.TryAcquire()==null,"uninitialized state fails closed");
Check(state.Initialize(s)&&!state.Initialize(s)&&state.IsQuiet&&state.Current==s,"one exact durable baseline");
using(var lease=state.TryAcquire())
{
    Check(lease!=null&&!state.IsQuiet,"active lease is not quiet");
    Check(Task.Run(()=>state.TryAcquire()==null&&!state.IsQuiet&&state.Current==s).GetAwaiter().GetResult(),"contended writer rejects without blocking coherent read");
    Check(lease.Adjust(FractionResourceKind.Materials,-20)&&lease.Adjust(FractionResourceKind.Drugs,2)&&lease.Current==new FractionResourceSnapshot(80,12,5),"checked resource deltas");
    Check(!lease.Adjust(FractionResourceKind.Medkits,-6)&&!lease.Adjust(FractionResourceKind.Materials,int.MaxValue)&&!lease.Set(FractionResourceKind.Drugs,-1),"negative and overflow rejected");
    Check(!lease.PublishCommitted(new FractionResourceSnapshot(99,10,5),lease.Current,lease.Current),"stale baseline cannot publish");
}
Check(!state.IsQuiet&&state.TrySave((before,after)=>before==s&&after==new FractionResourceSnapshot(80,12,5))&&state.IsQuiet,"pending snapshot commits exact baseline");
using(var lease=state.TryAcquire())Check(lease.Adjust(FractionResourceKind.Medkits,1),"prior valid adjustment");
Check(!state.TrySave((_,__)=>false)&&state.Frozen&&state.TryAcquire()==null&&!state.IsQuiet,"CAS conflict freezes only that counter scope");
var grantState=new FractionResourceState();grantState.Initialize(s);
using(var lease=grantState.TryAcquire())
{
    bool blocked=false;int calls=0;
    Check(lease.GuardGrant(()=>blocked,()=>{calls++;return -1;})==-1&&calls==1&&lease.Current==s&&!grantState.Frozen,
        "known failed inventory grant does not debit or freeze the resource counter");
    blocked=true;
    Check(lease.GuardGrant(()=>blocked,()=>{calls++;return 1;})==-1&&calls==1&&!grantState.Frozen,
        "already blocked inventory rejects without new counterpart freeze");
    blocked=false;
    Check(lease.GuardGrant(()=>blocked,()=>{calls++;blocked=true;return -1;})==-1&&calls==2&&grantState.Frozen,
        "unknown inventory grant freezes only affected resource lease");
}
var unrelated=new FractionResourceState();Check(unrelated.Initialize(s)&&unrelated.IsQuiet,"another faction scope remains writable");
var invalid=new FractionResourceState();
Check(!invalid.Initialize(new FractionResourceSnapshot(-1,2,3))&&invalid.Frozen&&invalid.Current.Materials==-1&&invalid.TryAcquire()==null,"invalid legacy counters frozen, not silently reset");
var uncertain=new FractionResourceState();uncertain.Initialize(s);
using(var lease=uncertain.TryAcquire())lease.Adjust(FractionResourceKind.Drugs,1);
Check(!uncertain.TrySave((_,__)=>throw new Exception("unknown durability"))&&uncertain.Frozen,"unknown write outcome freezes");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use disposable localhost regal_exam_test DB on non3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
var row=db.Fractions.Single(f=>f.Id==1);
var old=new FractionResourceSnapshot(row.Mats,row.Drugs,row.Medkits);
var next=new FractionResourceSnapshot(135,21,11);
try
{
    Check(FractionResourceStore.Save(db,1,old,next),"exact CAS changes all three counters");
    Check(!FractionResourceStore.Save(db,1,old,s),"old asynchronous baseline cannot overwrite resource settlement");
    Check(FractionResourceStore.Read(db,1)==next,"stale save leaves all counters");
    Check(!FractionResourceStore.Save(db,1,new FractionResourceSnapshot(next.Materials,next.Drugs,next.Medkits-1),s),"stale unrelated counter blocks full snapshot overwrite");
    using(var tx=db.BeginTransaction())
    {
        Check(FractionResourceStore.Save(db,1,next,s),"resource CAS can participate in larger transaction");
        tx.Rollback();
    }
    Check(FractionResourceStore.Read(db,1)==next,"transaction rollback leaves prior full counter set");
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return FractionResourceStore.Save(conn,1,next,new FractionResourceSnapshot(136+i,22,12));})));
    Check(race.Count(x=>x)==1,"one racing CAS wins");
}
finally
{
    db.Fractions.Where(f=>f.Id==1).Set(f=>f.Mats,old.Materials).Set(f=>f.Drugs,old.Drugs).Set(f=>f.Medkits,old.Medkits).Update();
}
Console.WriteLine($"{tests} faction resource state checks passed");
