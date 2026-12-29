using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var a=new FuelAuthoritySnapshot{Uuid=100,Login="test",Name="Test_User",FractionId=1,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",Lock="[]",RankAccess="{\"1\":[],\"2\":[]}",Departments="{}",Joined=DateTime.UtcNow};
var q=new CargoSnapshot{Authority=a,TargetFraction=14,FleetFraction=14,FleetRank=10,Plate="ARMYTEST",Model="barracks",Slots=25,CanMats=true,Kind=FractionResourceKind.Materials,
    Direction=StockMoneyDirection.Take,Stock=new FractionResourceSnapshot(10000,10,5),StockEpoch=1,Hour=12,AdminLevel=0,IsDriver=true,OnDuty=false,StockOpen=false};
ItemsData Row(int id,int slot,int n,short type=13,string data="")=>new ItemsData{AutoId=id,DataId="vehicle_"+q.Plate,Location="vehicle",SlotId=(short)slot,ItemId=type,ItemCount=n,ItemData=data};
var rows=new[]{Row(1,0,3900),Row(2,1,1,1)};
Check(FactionCargoStore.Valid(q)&&FactionCargoStore.TryPlan(q,200,rows,out var load)&&load.Changes.Count==2&&load.CargoBefore==3900&&load.CargoAfter==4100&&load.StockAfter.Materials==9800,"raid truck daytime loading exact stack plus empty slot");
q.Hour=9;Check(!FactionCargoStore.Valid(q),"raid and Army warehouse early-hour gate");q.Hour=12;
q.IsDriver=false;Check(FactionCargoStore.Valid(q),"legitimate raid passenger retained");
a.FractionId=7;Check(!FactionCargoStore.Valid(q),"unrelated government occupant cannot use Army raid exception");a.FractionId=1;
q.Model="cargobob";Check(!FactionCargoStore.Valid(q),"Cargobob load remains prohibited");q.Direction=StockMoneyDirection.Put;Check(FactionCargoStore.Valid(q),"Cargobob may unload Army stock");q.TargetFraction=1;q.StockOpen=true;Check(!FactionCargoStore.Valid(q),"Cargobob cannot unload non-Army");q.TargetFraction=14;q.StockOpen=false;q.Model="barracks";
q.Direction=StockMoneyDirection.Take;Check(!FactionCargoStore.TryPlan(q,4101,rows,out _),"original Barracks material cargo cap");
q.Direction=StockMoneyDirection.Put;q.Stock=new FractionResourceSnapshot(180000,10,5);Check(!FactionCargoStore.TryPlan(q,1,rows,out _),"legacy actor-faction material unload cap preserved");q.Stock=new FractionResourceSnapshot(10000,10,5);
Check(!FactionCargoStore.TryPlan(q,3901,rows,out _),"insufficient actual cargo rejects");
Check(!FactionCargoStore.TryPlan(q,1,new[]{Row(1,0,5,13,"custom")},out _),"custom payload not silently destroyed");
Check(!FactionCargoStore.TryPlan(q,1,new[]{Row(1,0,5),Row(2,0,5)},out _),"ambiguous cargo slots rejected");
q.FleetFraction=1;q.FleetRank=2;q.Model="youga";q.CanDrugs=true;q.TargetFraction=1;q.StockOpen=true;q.Direction=StockMoneyDirection.Take;q.Kind=FractionResourceKind.Drugs;
Check(FactionCargoStore.Valid(q)&&FactionCargoStore.TryPlan(q,10,Array.Empty<ItemsData>(),out _),"own-fleet leader may load virtual resource");
a.Rank=1;Check(!FactionCargoStore.Valid(q),"take-stock permission is required for non-Army loading");a.Rank=2;
q.Direction=StockMoneyDirection.Put;q.TargetFraction=6;q.StockOpen=true;Check(FactionCargoStore.Valid(q),"cross-faction unload permitted with real actor fleet");q.TargetFraction=1;
var intact=q.Stock;q.Stock=new FractionResourceSnapshot(-1,1,1);
Check(FactionCargoStore.ValidContext(q)&&!FactionCargoStore.Valid(q),"generic fleet context stays separate from invalid resource counters (legacy ore path)");
q.Stock=intact;

q.Kind=FractionResourceKind.Medkits;q.OnDuty=false;Check(!FactionCargoStore.Valid(q),"medkit unloading duty retained");q.OnDuty=true;
q.Direction=StockMoneyDirection.Take;q.CanMedkits=false;Check(!FactionCargoStore.Valid(q),"medkit loading requires actual capability");
q.Model="vapidse";q.Slots=70;q.CanMats=false;q.CanDrugs=true;q.CanMedkits=true;q.Stock=new FractionResourceSnapshot(100,10000,200);q.Direction=StockMoneyDirection.Take;q.TargetFraction=1;
Check(FactionCargoStore.TryPlan(q,70,Array.Empty<ItemsData>(),out var meds)&&meds.CargoAfter==70&&meds.Changes.Count==7&&!FactionCargoStore.TryPlan(q,71,Array.Empty<ItemsData>(),out _),"actual vapidse seventy-slot medkit cargo unit cap");
q.Direction=StockMoneyDirection.Put;q.TargetFraction=8;q.StockOpen=true;q.Stock=new FractionResourceSnapshot(100,10,1495);
Check(FactionCargoStore.TryPlan(q,5,new[]{Row(1,0,10,1)},out _)&&!FactionCargoStore.TryPlan(q,6,new[]{Row(1,0,10,1)},out _),"EMS target medkit limit 1500");
q.TargetFraction=6;q.Stock=new FractionResourceSnapshot(100,10,995);
Check(FactionCargoStore.TryPlan(q,5,new[]{Row(1,0,10,1)},out _)&&!FactionCargoStore.TryPlan(q,6,new[]{Row(1,0,10,1)},out _),"other target medkit limit 1000");
a.Rank=1;q.FleetRank=2;q.IsDriver=false;
Check(FactionCargoStore.Valid(q),"own-fleet passenger retains legitimate unload without driver's minimum rank");
q.IsDriver=true;Check(!FactionCargoStore.Valid(q),"own-fleet low-rank driver cannot use cargo");
a.Rank=2;q.Slots=25;q.CanMats=true;q.CanMedkits=false;

q.Kind=FractionResourceKind.Materials;q.FleetFraction=14;q.FleetRank=10;q.Model="barracks";q.CanDrugs=false;q.TargetFraction=14;q.StockOpen=false;q.Direction=StockMoneyDirection.Put;q.Stock=new FractionResourceSnapshot(100,10,5);q.IsDriver=true;q.OnDuty=false;
var p=new object();var account=new object();var character=new object();var session=new object();var member=new object();var faction=new object();var shape=new object();
var vehicle=new object();var local=new object();var fleetObject=new object();var target=new object();var stamp=DateTime.UtcNow;
var menus=new CargoIntentStore();
var menu=menus.Issue(q,null,true,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp);
Check(menu!=null&&menu.Matches(q,null,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp),"cargo menu exact native vehicle and stock context");
Check(!menu.Matches(q,null,p,account,character,session,member,faction,shape,new object(),local,fleetObject,target,stamp),"replacement vehicle cannot use old menu");
Check(menus.Take(a.Uuid,menu.Token,p,account,character,new object(),stamp)==null&&menus.Take(a.Uuid,menu.Token,p,account,character,session,stamp)==menu&&menus.Take(a.Uuid,menu.Token,p,account,character,session,stamp)==null,"exact session and single-use menu");
var drafts=new CargoIntentStore();var draft=drafts.Issue(q,rows,false,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp);
Check(draft!=null&&draft.Matches(q,rows,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp),"cargo draft binds exact stock and rows");
rows[0].ItemCount++;Check(!draft.Matches(q,rows,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp),"stale cargo row rejects old draft");rows[0].ItemCount--;
q.StockEpoch++;Check(!draft.Matches(q,rows,p,account,character,session,member,faction,shape,vehicle,local,fleetObject,target,stamp),"stock close reopen invalidates cargo draft");q.StockEpoch--;
Check(drafts.Take(a.Uuid,draft.Token,p,account,character,session,stamp.AddMinutes(2))==null,"cargo token expiry");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="CG"+Guid.NewGuid().ToString("N")[..6],login=tag+"user",name=tag+"_User";var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
a.Uuid=actor;a.Login=login;a.Name=name;a.Joined=now;q.Plate=tag;
var oldActor=db.Fractions.Single(f=>f.Id==1);var oldTarget=db.Fractions.Single(f=>f.Id==14);var oldRanks=db.Fractionranks.Where(r=>r.Fraction==1).ToArray();
db.Fractions.Where(f=>f.Id==1).Set(f=>f.Departments,"{}").Update();
var baseline=new FractionResourceSnapshot(90,10,5);db.Fractions.Where(f=>f.Id==14).Set(f=>f.Mats,90).Set(f=>f.Drugs,10).Set(f=>f.Medkits,5).Update();
db.Fractionranks.Where(r=>r.Fraction==1).Delete();db.Insert(new Fractionranks{Fraction=1,Rank=1,Name="Member",Access="[]"});db.Insert(new Fractionranks{Fraction=1,Rank=2,Name="Leader",Access="[]"});
db.Insert(new Fracranks{Uuid=actor,Name=name,Id=1,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
int fleet=db.InsertWithInt32Identity(new Fractionvehicles{Number=q.Plate,Fraction=14,Model="barracks",Rank=10,Defaultrank=10,Position="[]",Rotation="[]",Components="",Colorprim=0,Colorsec=0,IsDimension=0});
string owner="vehicle_"+q.Plate;
foreach(var row in new[]{Row(0,0,5),Row(0,1,10),Row(0,2,1,1)})db.InsertWithInt32Identity(row);
ItemsData[] Read()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
rows=Read();string beforeHash=FactionResourceTransferStore.ScopeHash(rows);Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
bool Unchanged()=>FractionResourceStore.Read(db,14)==baseline&&FactionResourceTransferStore.ScopeHash(Read())==beforeHash&&!db.GetTable<FactionCargoReceipt>().Any(r=>r.Operation==token);
CargoStatus Settle(out CargoResult result,Guid? operation=null,int amount=7,FractionResourceSnapshot? expected=null)=>FactionCargoStore.Settle(db,q,operation??op,amount,expected??baseline,rows,now,out result);
try
{
 Check(Unchanged(),"durable native plate cargo fixture");
 db.Fractionvehicles.Where(v=>v.Id==fleet).Set(v=>v.Rank,11).Update();Check(Settle(out _)==CargoStatus.Rejected&&Unchanged(),"stale exact fleet rank");db.Fractionvehicles.Where(v=>v.Id==fleet).Set(v=>v.Rank,10).Update();
 db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();Check(Settle(out _)==CargoStatus.Rejected&&Unchanged(),"member authority changed");db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
 using(var revoke=new ServerBD("MainDB"))
 {
    using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();
    var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return FactionCargoStore.Settle(conn,q,op,7,baseline,rows,now,out _);});
    await Task.Delay(50);tx.Commit();
    Check(await waiting==CargoStatus.Rejected&&Unchanged(),"concurrent role revoke wins");db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
 }
 int aliasFleet=db.InsertWithInt32Identity(new Fractionvehicles{Number=q.Plate.ToLowerInvariant(),Fraction=14,Model="barracks",Rank=10,Defaultrank=10,Position="[]",Rotation="[]",Components="",Colorprim=0,Colorsec=0,IsDimension=0});
 try{Check(Settle(out _)==CargoStatus.Rejected&&Unchanged(),"ambiguous normalized fleet plate rejected");}finally{db.Fractionvehicles.Where(v=>v.Id==aliasFleet).Delete();}
 var personalPending=new FactionResourceTransferReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+1,FractionId=14,Kind=1,Direction=2,Amount=1,StockEpoch=0,
    MaterialsBaseline=90,DrugsBaseline=10,MedkitsBaseline=5,MaterialsBefore=100,DrugsBefore=10,MedkitsBefore=5,MaterialsAfter=101,DrugsAfter=10,MedkitsAfter=5,InventoryBefore=1,InventoryAfter=0,
    BeforeHash=new string('a',64),AfterHash=new string('b',64),ChangesJson="[]",Created=now};
 db.Insert(personalPending);
 try{Check(Settle(out _)==CargoStatus.Rejected&&Unchanged(),"pending personal resource transfer excludes same target cargo stock");}finally{db.GetTable<FactionResourceTransferReceipt>().Where(x=>x.Operation==personalPending.Operation).Delete();}

 var first=rows.Single(x=>x.SlotId==0);db.ItemsData.Where(x=>x.AutoId==first.AutoId).Set(x=>x.ItemCount,4).Update();Check(Settle(out _)==CargoStatus.ReloadRequired&&FractionResourceStore.Read(db,14)==baseline,"stale actual cargo row");db.ItemsData.Where(x=>x.AutoId==first.AutoId).Set(x=>x.ItemCount,5).Update();
 Check(Settle(out _,expected:new FractionResourceSnapshot(90,9,5))==CargoStatus.StockConflict&&Unchanged(),"stale target stock tuple");
 db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON fraction_cargo_transfer_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced cargo receipt rollback'; END IF; END");
 try{bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt rollback preserves cargo and target stock");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
 var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return FactionCargoStore.Settle(conn,q,op,7,baseline,rows,now,out _);}catch(MySqlConnector.MySqlException){return CargoStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return CargoStatus.Rejected;}})));
 var receipt=db.GetTable<FactionCargoReceipt>().Single(r=>r.Operation==token);
 Check(race.Count(x=>x==CargoStatus.Applied)==1&&FractionResourceStore.Read(db,14)==new FractionResourceSnapshot(107,10,5)&&Read().Where(x=>x.ItemId==13).Sum(x=>x.ItemCount)==8&&!receipt.Published,"one exact cargo unload, conserved dirty target tuple");
 rows=Read();q.Stock=baseline=new FractionResourceSnapshot(107,10,5);q.Direction=StockMoneyDirection.Take;
 Check(Settle(out _,Guid.NewGuid())==CargoStatus.Rejected&&FactionCargoStore.HasPending(db,actor+1,14,"OTHER")&&FactionCargoStore.HasPending(db,actor+1,1,q.Plate),"pending scopes target fleet/plate and actor");
 var targetRanks=db.Fractionranks.Where(r=>r.Fraction==14).ToArray();
 string charOwner="char_"+actor;int charItem=db.InsertWithInt32Identity(new ItemsData{DataId=charOwner,Location="inventory",SlotId=0,ItemId=13,ItemCount=1,ItemData=""});
 db.Fractionranks.Where(r=>r.Fraction==14).Delete();db.Insert(new Fractionranks{Fraction=14,Rank=1,Name="Member",Access="[]"});db.Insert(new Fractionranks{Fraction=14,Rank=2,Name="Leader",Access="[]"});
 db.Fractions.Where(f=>f.Id==14).Set(f=>f.Departments,"{}").Update();db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Id,14).Update();
 try
 {
    var personalAuth=FuelLimitIntent.Copy(a);personalAuth.FractionId=14;
    var personal=new ResourceTransferSnapshot{Authority=personalAuth,Kind=FractionResourceKind.Materials,Direction=StockMoneyDirection.Put,Stock=baseline,StockEpoch=1,Open=true};
    var charRows=db.ItemsData.Where(x=>x.DataId==charOwner).ToArray();
    Check(FactionResourceTransferStore.Settle(db,personal,Guid.NewGuid(),1,baseline,charRows,now,out _)==ResourceTransferStatus.Rejected&&
        db.ItemsData.Single(x=>x.AutoId==charItem).ItemCount==1&&FractionResourceStore.Read(db,14)==baseline,"pending cargo receipt blocks personal stock transfer before any item mutation");
 }
 finally
 {
    db.ItemsData.Where(x=>x.AutoId==charItem).Delete();db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Id,1).Update();db.Fractions.Where(f=>f.Id==14).Set(f=>f.Departments,oldTarget.Departments).Update();
    db.Fractionranks.Where(r=>r.Fraction==14).Delete();foreach(var rank in targetRanks)db.Insert(rank);
 }

 receipt.AfterHash="bad";Check(!FactionCargoStore.MarkPublished(db,receipt),"wrong exact ack rejected");receipt=db.GetTable<FactionCargoReceipt>().Single(r=>r.Operation==token);
 Check(FactionCargoStore.MarkPublished(db,receipt)&&!FactionCargoStore.MarkPublished(db,receipt)&&Settle(out _)==CargoStatus.Rejected,"exact ack and replay");
 Check(Settle(out var loadResult,Guid.NewGuid(),7)==CargoStatus.Applied&&loadResult.Receipt.CargoAfter==15&&FractionResourceStore.Read(db,14)==new FractionResourceSnapshot(100,10,5)&&Read().Where(x=>x.ItemId==13).Sum(x=>x.ItemCount)==15,"exact load opposite delta");
 Check(FactionCargoStore.MarkPublished(db,loadResult.Receipt),"load exact ack");
 db.ItemsData.Where(x=>x.DataId==owner&&x.ItemId==13).Delete();
 rows=Read();baseline=q.Stock=new FractionResourceSnapshot(100,10,5);q.Direction=StockMoneyDirection.Take;
 var freshOp=Guid.NewGuid();string freshToken=freshOp.ToString("N"),freshHash=FactionResourceTransferStore.ScopeHash(rows);
 db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON fraction_cargo_transfer_receipts FOR EACH ROW BEGIN IF NEW.operation='{freshToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced new cargo rollback'; END IF; END");
 try{bool failed=false;try{Settle(out _,freshOp,20);}catch(Exception){failed=true;}Check(failed&&FactionResourceTransferStore.ScopeHash(Read())==freshHash&&FractionResourceStore.Read(db,14)==baseline,"fresh cargo SQL slot and stock roll back together");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
 Check(Settle(out var fresh,freshOp,20)==CargoStatus.Applied&&fresh.Plan.Changes.Single().Before==null&&fresh.Plan.Changes.Single().After.AutoId>0&&
    fresh.Receipt.CargoAfter==20&&FractionResourceStore.Read(db,14)==new FractionResourceSnapshot(80,10,5),"fresh cargo grant creates one exact SQL identity");
 Check(FactionCargoStore.MarkPublished(db,fresh.Receipt),"fresh cargo ack");

}
finally
{
 db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<FactionCargoReceipt>().Where(r=>r.Actor==actor).Delete();db.ItemsData.Where(x=>x.DataId==owner).Delete();db.Fractionvehicles.Where(v=>v.Id==fleet).Delete();db.Fracranks.Where(r=>r.Uuid==actor).Delete();
 db.Fractionranks.Where(r=>r.Fraction==1).Delete();foreach(var rank in oldRanks)db.Insert(rank);db.Fractions.Where(f=>f.Id==1).Set(f=>f.Departments,oldActor.Departments).Update();
 db.Fractions.Where(f=>f.Id==14).Set(f=>f.Mats,oldTarget.Mats).Set(f=>f.Drugs,oldTarget.Drugs).Set(f=>f.Medkits,oldTarget.Medkits).Update();
 db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} faction cargo checks passed");
