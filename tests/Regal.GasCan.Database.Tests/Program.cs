using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(GasCanStore.TryQuote(0,100,out int next)&&next==15&&GasCanStore.TryQuote(99,100,out next)&&next==100,"one can up to 15 liters");
Check(!GasCanStore.TryQuote(-1,100,out _)&&!GasCanStore.TryQuote(100,100,out _)&&!GasCanStore.TryQuote(0,501,out _)&&!GasCanStore.TryQuote(0,0,out _),"full and invalid tank cannot consume");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="GC"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",name=tag+"_User",owner=tag+"_Owner";
var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',2,'','[]',0)",new DataParameter("first",tag));int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string plate=("GC"+tag[^6..]).ToUpperInvariant(),orgPlate=("GO"+tag[^6..]).ToUpperInvariant(),nativePlate=("GN"+tag[^6..]).ToUpperInvariant();
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=400,Fuel=45,Components="{}",Tag="",Keynum=4});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor,Name=tag+"Org",Ranks="{}",Departments="{}",Status=1});
db.Insert(new Orgvehicles{Organization=org,Number=orgPlate,Model="adder",Position=0,Rank=2,Components="{}",Petrol=50});
string dataId="char_"+actor;
var source=new ItemsData{DataId=dataId,Location="inventory",SlotId=0,ItemId=2,ItemCount=2,ItemData=""};
source.AutoId=db.InsertWithInt32Identity(source);
var q=new GasCanSnapshot{ActorUuid=actor,Login=login,Name=name,Target=MechanicTargetKind.Personal,VehicleId=car,Plate=plate,Model="adder",VehicleOwner=owner,KeyNum=4,Fuel=20,MaxFuel=100,Source=source};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Fuel()=>db.Vehicles.Single(v=>v.AutoId==car).Fuel;
int Count()=>db.ItemsData.SingleOrDefault(i=>i.AutoId==source.AutoId)?.ItemCount??0;
bool Unchanged()=>Fuel()==45&&Count()==2&&!db.GetTable<GasCanReceipt>().Any(r=>r.Operation==token);
GasCanResult Use(Guid? operation=null)=>GasCanStore.Consume(db,q,operation??op,now);
try
{
    Check(GasCanStore.Valid(q)&&Unchanged(),"valid passenger-owned inventory and third-party vehicle fixture");
    q.Name+="X";Check(Use()==null&&Unchanged(),"stale actor name");q.Name=name;
    q.Source.ItemId=3;Check(Use()==null&&Unchanged(),"wrong item type");q.Source.ItemId=2;
    q.Source.ItemCount=1;Check(Use()==null&&Unchanged(),"stale item count");q.Source.ItemCount=2;
    q.Source.ItemData="x";Check(Use()==null&&Unchanged(),"stale item data");q.Source.ItemData="";
    q.Source.SlotId=1;Check(Use()==null&&Unchanged(),"stale item slot");q.Source.SlotId=0;
    q.Source.DataId="char_0";Check(Use()==null&&Unchanged(),"wrong inventory owner");q.Source.DataId=dataId;
    q.KeyNum++;Check(Use()==null&&Unchanged(),"stale vehicle key");q.KeyNum--;
    q.VehicleOwner+="X";Check(Use()==null&&Unchanged(),"stale vehicle owner");q.VehicleOwner=owner;
    db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Demorgan,1).Update();Check(Use()==null&&Unchanged(),"demorgan rejected");db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Demorgan,0).Update();
    var stationToken=Guid.NewGuid().ToString("N");
    db.Insert(new StationFuelReceipt{Operation=stationToken,Buyer=actor+1,BizId=1,Target=1,VehicleId=car,Plate=plate,Model="adder",Price=1,Liters=1,FuelBefore=20,FuelAfter=21,PersistedFuelBefore=45,BuyerBefore=2,BuyerAfter=1,Created=now});
    try{Check(Use()==null&&Unchanged(),"pending station receipt for different actor blocks exact asset");}
    finally{db.GetTable<StationFuelReceipt>().Where(r=>r.Operation==stationToken).Delete();}
    var govtToken=Guid.NewGuid().ToString("N");
    db.Insert(new GovernmentStationFuelReceipt{Operation=govtToken,Buyer=actor,BizId=1,FractionId=6,Plate=nativePlate,Model="123",Price=1,Liters=1,FuelBefore=20,FuelAfter=21,BudgetBefore=1,BudgetAfter=0,DayKey=20261229,CityBefore=1,CityAfter=0,Created=now});
    try{Check(Use()==null&&Unchanged(),"pending government receipt for same actor blocks gas can");}
    finally{db.GetTable<GovernmentStationFuelReceipt>().Where(r=>r.Operation==govtToken).Delete();}
    var mechToken=Guid.NewGuid().ToString("N");
    db.Insert(new MechanicServiceReceipt{Operation=mechToken,Buyer=actor+1,Seller=actor+2,Kind=2,Target=1,VehicleId=car,Plate=plate,Model="adder",Price=1,Liters=1,BuyerBefore=2,BuyerAfter=1,SellerBefore=1,SellerAfter=2,CargoBefore=1,CargoAfter=0,FuelBefore=20,FuelAfter=21,Created=now});
    try{Check(Use()==null&&Unchanged(),"pending mechanic receipt blocks same asset");}
    finally{db.GetTable<MechanicServiceReceipt>().Where(r=>r.Operation==mechToken).Delete();}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON gas_can_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced gas can receipt failure'; END IF; END");
    try{bool failed=false;try{Use();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back items and fuel");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return GasCanStore.Consume(conn,q,op,now);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var paid=race.Single(r=>r!=null);
    Check(paid.Receipt.FuelBefore==20&&paid.Receipt.PersistedFuelBefore==45&&paid.Receipt.FuelAfter==35&&Fuel()==35&&Count()==1&&paid.AfterItem.AutoId==source.AutoId,"one racing stack decrement plus personal fuel commit");
    Check(GasCanStore.HasPending(db,actor,q.Target,car,0,plate)&&GasCanStore.HasPending(db,actor+1,q.Target,car,0,plate),"pending actor and asset blocked");
    q.Source.ItemCount=1;q.Fuel=35;Check(Use(Guid.NewGuid())==null,"pending native blocks new use");
    paid.Receipt.FuelAfter++;Check(!GasCanStore.MarkPublished(db,paid.Receipt),"mismatched acknowledgment rejected");paid.Receipt.FuelAfter--;
    Check(GasCanStore.MarkPublished(db,paid.Receipt)&&!GasCanStore.MarkPublished(db,paid.Receipt)&&Use()==null,"exact acknowledgment and old token replay");
    q.Source.ItemCount=2;Check(Use(Guid.NewGuid())==null&&Fuel()==35&&Count()==1,"distinct stale observed stack cannot consume again");q.Source.ItemCount=1;
    q.Fuel=99;
    var last=Use(Guid.NewGuid());
    Check(last!=null&&last.AfterItem==null&&Fuel()==100&&Count()==0,"fresh click consumes exactly last can and caps tank");
    Check(GasCanStore.MarkPublished(db,last.Receipt),"last can publication acknowledged");
    var fast=new ItemsData{DataId=dataId,Location="fastSlots",SlotId=1,ItemId=2,ItemCount=1,ItemData=""};fast.AutoId=db.InsertWithInt32Identity(fast);
    q.Source=fast;q.Target=MechanicTargetKind.Native;q.VehicleId=0;q.VehicleOwner=null;q.Fuel=30;
    Check(Use(Guid.NewGuid())==null,"persistent plate cannot masquerade as native");
    q.Target=MechanicTargetKind.Organization;q.OrgId=org;q.OrgSlot=0;q.OrgRank=1;q.Plate=orgPlate;
    Check(Use(Guid.NewGuid())==null,"stale organization rank rejected");q.OrgRank=2;
    var orgFill=Use(Guid.NewGuid());
    Check(orgFill!=null&&orgFill.AfterItem==null&&db.Orgvehicles.Single(v=>v.Organization==org).Petrol==45&&orgFill.Receipt.PersistedFuelBefore==50,"fast slot consumption and exact organization fuel");
    Check(GasCanStore.MarkPublished(db,orgFill.Receipt),"organization publication acknowledged");
    var nativeItem=new ItemsData{DataId=dataId,Location="inventory",SlotId=1,ItemId=2,ItemCount=1,ItemData=""};nativeItem.AutoId=db.InsertWithInt32Identity(nativeItem);
    q.Source=nativeItem;q.Target=MechanicTargetKind.Native;q.OrgId=0;q.Plate=nativePlate;
    var native=Use(Guid.NewGuid());Check(native!=null&&native.Receipt.PersistedFuelBefore==-1&&native.Receipt.FuelAfter==45&&native.AfterItem==null,"native-only receipt and consumption");
    Check(GasCanStore.MarkPublished(db,native.Receipt),"native publication acknowledged");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<GasCanReceipt>().Where(r=>r.Actor==actor).Delete();
    db.ItemsData.Where(i=>i.DataId==dataId).Delete();db.Orgvehicles.Where(v=>v.Organization==org).Delete();db.Organizations.Where(o=>o.Organization==org).Delete();
    db.Vehicles.Where(v=>v.AutoId==car).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} gas can checks passed");
