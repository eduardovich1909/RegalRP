using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
int checks=0;
void Check(bool v,string label){if(!v)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
var state=new FractionTreasuryState();
Check(state.TryAcquire()==null,"unloaded treasury refuses mutation");
Check(!state.IsQuiet,"unloaded treasury is not shutdown-safe");
Check(state.Initialize(100)&&!state.Initialize(0)&&state.Balance==100,"confirmed initial balance cannot be reset by repeated load");
using(var lease=state.TryAcquire())
{
    Check(lease!=null&&lease.CanAdjust(50)&&lease.Adjust(50)&&state.Balance==150,"leased pending delta");
    Check(!lease.CanAdjust(int.MaxValue)&&!lease.Adjust(int.MaxValue)&&state.Balance==150,"overflow denied");
    Check(lease.Persisted==100&&lease.Current==150,"pending delta distinct from durable baseline");
    Check(lease.Adjust(-200)&&state.Balance==-50,"existing signed treasury debt preserved");
    Check(lease.Adjust(200),"restore fixture");
}
Check(!state.TrySave((baseline,current)=>false)&&state.Frozen&&state.TryAcquire()==null,"CAS mismatch freezes future writers");
var known=new FractionTreasuryState();known.Initialize(100);
using(var q=known.TryAcquire())Check(q.Adjust(50),"pending before checkpoint");
Check(!known.IsQuiet,"pending treasury blocks shutdown");
Check(known.TrySave((b,c)=>b==100&&c==150),"checkpoint updates baseline");
Check(known.IsQuiet,"confirmed treasury is shutdown-safe");
using(var active=known.TryAcquire())Check(!known.IsQuiet,"held treasury lease blocks even reentrant quiet observation");
using(var q=known.TryAcquire())Check(q.Persisted==150&&q.Current==150,"confirmed baseline publication");
var failing=new FractionTreasuryState();failing.Initialize(100);
using(var q=failing.TryAcquire())q.Adjust(20);
Check(!failing.TrySave((b,c)=>throw new Exception("unknown"))&&failing.Frozen&&!failing.Initialize(120),"unknown save freezes and cannot be overwritten by reinitialization");
Check(!failing.IsQuiet,"unknown treasury result blocks shutdown");

// Dedicated synthetic faction ID, no live CITY mutation.
using var db=new ServerBD("MainDB");
int id=900001;
if(db.Fractions.Any(f=>f.Id==id))throw new Exception("Fixture ID collision.");
db.Insert(new Fractions{Id=id,Money=100,Clothingsets="",Weapons="[]",Departments="{}",TasksData="[]",Discord=""});
try
{
    var t=new FractionTreasuryState();t.Initialize(100);
    using(var q=t.TryAcquire())q.Adjust(50);
    Check(t.TrySave((b,c)=>FractionTreasuryStore.Save(db,id,b,c))&&db.Fractions.Single(f=>f.Id==id).Money==150,"actual treasury CAS commits pending balance");
    Check(!FractionTreasuryStore.Save(db,id,100,999)&&db.Fractions.Single(f=>f.Id==id).Money==150,"old snapshot cannot overwrite confirmed balance");
    using(var q=t.TryAcquire())q.Adjust(40);
    using var started=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
    var worker=Task.Run(()=>t.TrySave((b,c)=>{
        using var conn=new ServerBD("MainDB");started.Set();release.Wait();
        return FractionTreasuryStore.Save(conn,id,b,c);
    }));
    Check(started.Wait(10000),"save worker owns shared gate");
    try{Check(t.TryAcquire()==null,"mutation/partial commit cannot interleave with save gate");Check(!t.IsQuiet,"active persistence worker blocks shutdown");}
    finally{release.Set();}
    Check(await worker&&db.Fractions.Single(f=>f.Id==id).Money==190,"worker commits actual latest baseline");
    using(var q=t.TryAcquire())
    {
        Check(q.Persisted==190&&q.Adjust(10),"pending delta before compound settlement");
        // Simulate another durable transaction: same gate and exact CAS.
        Check(FractionTreasuryStore.Save(db,id,q.Persisted,q.Current+30)&&q.PublishCommitted(190,200,230),"compound commit publishes full pending plus credit");
    }
    Check(db.Fractions.Single(f=>f.Id==id).Money==230&&t.Balance==230,"DB and runtime agree");
    Check(!FractionTreasuryStore.Save(db,id,190,999)&&db.Fractions.Single(f=>f.Id==id).Money==230,"stale worker save after compound transaction rejected");
    using(var q=t.TryAcquire())q.Adjust(1);
    db.Fractions.Where(f=>f.Id==id).Set(f=>f.Money,240).Update();
    Check(!t.TrySave((b,c)=>FractionTreasuryStore.Save(db,id,b,c))&&t.Frozen&&t.TryAcquire()==null&&db.Fractions.Single(f=>f.Id==id).Money==240,
        "external durable change freezes cached stale writes without loss");
    Console.WriteLine($"{checks} treasury checks passed.");
}
finally{db.Fractions.Where(f=>f.Id==id).Delete();}
