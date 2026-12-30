using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var now=DateTime.UtcNow;
var position=new GroundPosition(1,2,3,0,0,0,0);
Check(!position.Near(new GroundPosition(1,2,3,0,0,0,1),5),"dimension mismatch");
Check(!position.Near(new GroundPosition(6,2,3,0,0,0,0),5),"exactly five meters rejected");
Check(!position.Near(new GroundPosition(double.NaN,2,3,0,0,0,0),5),"nonfinite ground location rejected");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="GD"+Guid.NewGuid().ToString("N")[..6],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string owner="char_"+actor;
ItemsData[] Scope()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
var source=new ItemsData{DataId=owner,Location="inventory",SlotId=0,ItemId=13,ItemCount=50,ItemData=""};
source.AutoId=db.InsertWithInt32Identity(source);
var dropId=Guid.NewGuid();
GroundDropResult Drop(int n)=>GroundDropStore.Drop(db,actor,login,name,dropId,source,n,Scope(),position,position,now);
try
{
    Check(GroundDropStore.Drop(db,actor,"wrong",name,dropId,source,20,Scope(),position,position,now)==null,"wrong account rejects");
    Check(Drop(51)==null&&Scope().Single().ItemCount==50,"overdrop rejects");
    var first=Drop(20);Check(first!=null&&first.Item.ItemCount==20&&first.Item.AutoId!=source.AutoId&&Scope().Single().ItemCount==30,"atomic partial drop");
    Check(first.Ground.Expires>now.AddMinutes(359)&&first.Ground.Expires<=now.AddMinutes(360),"original 360 minute expiry");
    Check(GroundDropStore.ReadGround(db,first.Ground)?.AutoId==first.Item.AutoId&&GroundDropStore.Reconcile(db,first.Receipt),"startup reconciliation exact committed ground and actor state");
    db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemCount,29).Update();
    Check(!GroundDropStore.Reconcile(db,first.Receipt),"recovery rejects changed actor snapshot rather than replaying a grant");
    db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemCount,30).Update();
    string hash=first.Receipt.ActorHash;first.Receipt.ActorHash=new string('f',64);
    Check(!GroundDropStore.MarkPublished(db,first.Receipt),"unpublished receipt with altered exact actor scope cannot acknowledge");
    first.Receipt.ActorHash=hash;
    Check(GroundDropStore.HasPending(db,actor,"unrelated")&&GroundDropStore.HasPending(db,-1,first.Ground.Id)&&
          !GroundDropStore.HasPending(db,-1,"unrelated"),"pending scope is exact actor or drop, not unrelated actors");
    Check(Drop(20)==null,"replay and stale source reject");
    Check(GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),first.Ground,first.Item,Scope(),50,50,position,now)==null,"pending receipt blocks pickup until publication");
    Check(GroundDropStore.MarkPublished(db,first.Receipt)&&!GroundDropStore.MarkPublished(db,first.Receipt),"single exact acknowledgement");
    var bad=new GroundPosition(1,2,3,0,0,0,1);
    Check(GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),first.Ground,first.Item,Scope(),50,50,bad,now)==null,"pickup wrong dimension");
    Check(GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),first.Ground,first.Item,Scope(),50,50,position,first.Ground.Expires)==null,"expired pickup rejects");
    var additional=new ItemsData{DataId=owner,Location="fastSlots",SlotId=0,ItemId=13,ItemCount=10,ItemData=""};
    additional.AutoId=db.InsertWithInt32Identity(additional);
    var partial=GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),first.Ground,first.Item,Scope(),50,50,position,now);
    Check(partial!=null&&partial.Item.ItemCount==10&&Scope().Sum(x=>x.ItemCount)==50,"capacity-limited partial pickup persists remainder");
    Check(GroundDropStore.Reconcile(db,partial.Receipt)&&GroundDropStore.MarkPublished(db,partial.Receipt),"partial pickup exact recovery and ack");
    Check(GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),first.Ground,first.Item,Scope(),50,50,position,now)==null,"stale ground count rejects");
    db.ItemsData.Where(x=>x.AutoId==additional.AutoId).Delete();
    var whole=GroundDropStore.Pickup(db,actor,login,name,Guid.NewGuid(),partial.Ground,partial.Item,Scope(),50,50,position,now);
    Check(whole!=null&&whole.Ground==null&&db.GetTable<GroundDropRow>().Count(x=>x.Id==first.Ground.Id)==0&&Scope().Sum(x=>x.ItemCount)==50,"whole pickup atomically retires drop");
    Check(GroundDropStore.Reconcile(db,whole.Receipt)&&GroundDropStore.MarkPublished(db,whole.Receipt),"whole pickup exact recovery and ack");
    var fullSource=Scope().First();var full=GroundDropStore.Drop(db,actor,login,name,Guid.NewGuid(),fullSource,fullSource.ItemCount.Value,Scope(),position,position,now);
    Check(full!=null&&full.Item.AutoId==fullSource.AutoId&&GroundDropStore.MarkPublished(db,full.Receipt),"whole drop retains SQL identity");
    Check(GroundDropStore.Expire(db,Guid.NewGuid(),full.Ground,full.Item,now)==null,"expiry cannot delete unexpired item");
    var expired=GroundDropStore.Expire(db,Guid.NewGuid(),full.Ground,full.Item,full.Ground.Expires);
    Check(expired!=null&&GroundDropStore.Reconcile(db,expired)&&GroundDropStore.MarkPublished(db,expired)&&!db.ItemsData.Any(x=>x.AutoId==full.Item.AutoId),"expiry deletes exact row once");
    Check(GroundDropStore.Expire(db,Guid.NewGuid(),full.Ground,full.Item,full.Ground.Expires)==null,"expiry replay is inert");
    db.GetTable<GroundDropReceipt>().Where(x=>x.Operation==expired.Operation).Delete();
    var raceSource=new ItemsData{DataId=owner,Location="inventory",SlotId=0,ItemId=13,ItemCount=10,ItemData=""};
    raceSource.AutoId=db.InsertWithInt32Identity(raceSource);
    var before=Scope();
    var rollbackId=Guid.NewGuid();
    db.Execute("CREATE TRIGGER ground_test_rollback BEFORE INSERT ON ground_drop_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='ground test rollback'");
    bool failed=false;
    try{GroundDropStore.Drop(db,actor,login,name,rollbackId,raceSource,5,before,position,position,now);}
    catch{failed=true;}
    finally{db.Execute("DROP TRIGGER ground_test_rollback");}
    Check(failed&&FactionResourceTransferStore.EqualScope(before,Scope())&&!db.GetTable<GroundDropRow>().Any(x=>x.Id==rollbackId.ToString("N"))&&
          !db.ItemsData.Any(x=>x.DataId==GroundDropStore.Owner(rollbackId.ToString("N"))),"forced receipt failure rolls back source/ground/metadata");
    db.ItemsData.Where(x=>x.AutoId==raceSource.AutoId).Set(x=>x.ItemData,"new").Update();
    Check(GroundDropStore.Drop(db,actor,login,name,Guid.NewGuid(),raceSource,5,before,position,position,now)==null,"stale SQL data snapshot rejected");
    db.ItemsData.Where(x=>x.AutoId==raceSource.AutoId).Set(x=>x.ItemData,"").Update();
    var race=GroundDropStore.Drop(db,actor,login,name,Guid.NewGuid(),raceSource,10,Scope(),position,position,now);
    Check(race!=null&&GroundDropStore.MarkPublished(db,race.Receipt),"race fixture");
    var emptyScope=Scope();
    GroundDropResult Attempt()
    {
        try{using var local=new ServerBD("MainDB");return GroundDropStore.Pickup(local,actor,login,name,Guid.NewGuid(),race.Ground,race.Item,emptyScope,50,50,position,now);}
        catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1213||e.Number==1205){return null;}
    }
    var tasks=new[]{Task.Run(Attempt),Task.Run(Attempt)};Task.WaitAll(tasks);
    var success=tasks.Select(t=>t.Result).Where(x=>x!=null).ToArray();
    Check(success.Length==1&&Scope().Sum(x=>x.ItemCount)==10&&!db.GetTable<GroundDropRow>().Any(x=>x.Id==race.Ground.Id),"two concurrent pickup attempts conserve quantity and retire exactly once");
    Check(GroundDropStore.Reconcile(db,success[0].Receipt)&&GroundDropStore.MarkPublished(db,success[0].Receipt),"concurrent winner acknowledged");
    var filled=Enumerable.Range(0,100).Select(i=>new ItemsData{AutoId=i+1,DataId=owner,Location="inventory",SlotId=(short)i,ItemId=1,ItemCount=1,ItemData=""}).ToArray();
    Check(GroundDropStore.TryPickupPlan(actor,filled.Take(99).ToArray(),race.Item,50,50,out var lastSlot)&&lastSlot.Any(c=>c.After?.SlotId==99),"real final slot 99 accepts pickup");
    Check(!GroundDropStore.TryPickupPlan(actor,filled,race.Item,50,50,out _),"full dissimilar inventory rejects");
    var wrongReceipt=success[0].Receipt;wrongReceipt.Remaining=1;
    Check(!GroundDropStore.MarkPublished(db,wrongReceipt),"mutated receipt cannot acknowledge");

}
finally
{
    foreach(var d in db.GetTable<GroundDropRow>().Where(x=>x.Creator==actor).ToArray())
    {db.ItemsData.Where(x=>x.DataId==GroundDropStore.Owner(d.Id)).Delete();db.GetTable<GroundDropRow>().Where(x=>x.Id==d.Id).Delete();}
    db.GetTable<GroundDropReceipt>().Where(x=>x.Actor==actor).Delete();
    db.ItemsData.Where(x=>x.DataId==owner).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} ground drop checks passed.");
