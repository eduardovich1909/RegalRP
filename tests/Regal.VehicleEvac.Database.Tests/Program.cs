using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(VehicleEvacStore.AlreadyAt(1,2,3,0,1,2,3,0)&&!VehicleEvacStore.AlreadyAt(1,2,3,0,1,2,3,1)&&!VehicleEvacStore.AlreadyAt(1,2,3,0,5,9,3,0),"exact destination proximity and dimension");
var personal=new System.Collections.Concurrent.ConcurrentDictionary<string,object>();var garageMap=new System.Collections.Concurrent.ConcurrentDictionary<string,object>();
var exact=new object();var wrong=new object();personal["PLATE"]=exact;
Check(VehicleEvacStore.TryMoveRegistry(personal,garageMap,"PLATE",exact,false)&&!personal.ContainsKey("PLATE")&&ReferenceEquals(garageMap["PLATE"],exact),"same handle enters exact garage map");
Check(VehicleEvacStore.TryMoveRegistry(personal,garageMap,"PLATE",exact,true)&&!garageMap.ContainsKey("PLATE")&&ReferenceEquals(personal["PLATE"],exact),"same handle leaves garage and restores exact personal map");
garageMap["PLATE"]=wrong;Check(!VehicleEvacStore.TryMoveRegistry(personal,garageMap,"PLATE",exact,false)&&ReferenceEquals(garageMap["PLATE"],wrong)&&ReferenceEquals(personal["PLATE"],exact),"conflicting map cannot overwrite another handle");
garageMap.Clear();Check(!VehicleEvacStore.TryMoveRegistry(personal,garageMap,"PLATE",wrong,false)&&ReferenceEquals(personal["PLATE"],exact),"wrong native reference rejected");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="VE"+Guid.NewGuid().ToString("N")[..8],login=tag+"evac",name=tag+"_User",owner=tag+"_Owner";
var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',1000,'','[]',0)",new DataParameter("first",tag));int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string plate=("VE"+tag[^6..]).ToUpperInvariant();string oldPosition="{\"x\":10,\"y\":20,\"z\":30}",oldRotation="{\"x\":0,\"y\":0,\"z\":45}";
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=500,Fuel=45,Components="{}",Tag="",Keynum=4,Position=oldPosition,Rotation=oldRotation});
int garage=Random.Shared.Next(2000000,20000000),house=garage+1;
string slots=$"{{\"0\":{car}}}",residents="{\""+name+"\":{\"isPark\":true,\"isFurniture\":false}}";
string parkPos="{\"x\":100,\"y\":200,\"z\":30}",parkRot="{\"x\":0,\"y\":0,\"z\":90}";
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position=parkPos,Rotation=parkRot,CarSlots=slots});
db.Insert(new Houses{Id=house.ToString(),Owner=owner,Type=1,Garage=garage,Position="{}",Price=10000,Roommates=residents});
var q=new VehicleRepairSnapshot{Actor=actor,Login=login,Name=name,Price=200,CacheHealth=500,NativeHealth=500,Fuel=20,Capacity=100,
    Vehicle=new AdminClearVehicleSnapshot{Id=car,Number=plate,Owner=owner,Model="adder",KeyNum=4},HouseId=house.ToString(),HouseOwner=owner,Roommates=residents,GarageId=garage,GarageBaseType=0,GarageUpgrade=-1,GarageSlots=slots};
var ev=new VehicleEvacSnapshot{Asset=q,Destination=VehicleEvacDestination.Interior,Dimension=123456,Slot=0,X=100,Y=200,Z=30,Heading=90,SourceX=10,SourceY=20,SourceZ=30,SourceDimension=0};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money.Value;
Vehicles Car()=>db.Vehicles.Single(v=>v.AutoId==car);
bool Unchanged()=>Cash()==1000&&Car().Fuel==45&&Car().Health==500&&Car().Position==oldPosition&&Car().Rotation==oldRotation&&!db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==token);
VehicleEvacResult Move(Guid? operation=null,int cash=1000)=>VehicleEvacStore.Settle(db,ev,operation??op,cash,now);
try
{
    Check(VehicleEvacStore.Valid(ev)&&Unchanged(),"shared resident and exact interior slot allowed");
    q.CacheHealth=0;Check(!VehicleEvacStore.Valid(ev)&&Move()==null&&Unchanged(),"destroyed ground car must restore before evacuation");q.CacheHealth=500;
    ev.SourceDimension=1;Check(Move()==null&&Unchanged(),"foreign private dimension rejected");ev.SourceDimension=0;
    ev.Slot=1;Check(Move()==null&&Unchanged(),"wrong garage slot rejected");ev.Slot=0;
    ev.X=float.NaN;Check(Move()==null&&Unchanged(),"nonfinite target rejected");ev.X=100;
    q.Roommates="{}";Check(Move()==null&&Unchanged(),"arbitrary actor rejected");q.Roommates=residents;
    Check(Move(cash:199)==null&&Move(cash:999)==null&&Unchanged(),"insufficient and stale wallet cannot move");
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,"{}").Update();Check(Move()==null&&Unchanged(),"stale assigned slot rejected");db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();
    int ticket=db.InsertWithInt32Identity(new Vehicletickets{VehAutoId=car,VehNumber=plate,Model="adder",HolderName=owner,PolicName="Test",Text="Test",Link="",Time=now,Price=100,IsEvac=true,Type=0});
    try{Check(Move()==null&&Unchanged(),"active impound rejected");}finally{db.Vehicleticket.Where(t=>t.AutoId==ticket).Delete();}
    string pending=Guid.NewGuid().ToString("N");
    db.Insert(new GasCanReceipt{Operation=pending,Actor=actor+1,Target=1,VehicleId=car,Plate=plate,Model="adder",SourceId=1,SourceLocation="inventory",SourceSlot=0,SourceData="",CountBefore=1,CountAfter=0,FuelBefore=20,FuelAfter=35,PersistedFuelBefore=45,Created=now});
    try{Check(Move()==null&&Unchanged(),"pending gas can blocks exact asset");}finally{db.GetTable<GasCanReceipt>().Where(r=>r.Operation==pending).Delete();}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON vehicle_evac_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced evac receipt failure'; END IF; END");
    try{bool failed=false;try{Move();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back cash fuel health and destination");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return VehicleEvacStore.Settle(conn,ev,op,1000,now);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var paid=race.Single(r=>r!=null);
    Check(paid.Receipt.Price==200&&paid.Receipt.HealthAfter==1000&&paid.Receipt.Fuel==20&&paid.Receipt.DbFuelBefore==45&&paid.Receipt.DbPositionBefore==oldPosition&&paid.Receipt.DbHealthBefore==500&&Cash()==800&&Car().Health==1000&&Car().Fuel==20&&Car().Position==""&&Car().Rotation=="","one exact paid interior evacuation commits canonical garage location");
    Check(VehicleEvacStore.HasPending(db,actor,0,"OTHER")&&VehicleEvacStore.HasPending(db,actor+1,car,plate),"pending actor and asset block");
    Check(Move(Guid.NewGuid(),800)==null,"pending native blocks new evacuation");
    q.NativeHealth=0;q.CacheHealth=0;
    Check(VehicleRepairStore.Repair(db,q,Guid.NewGuid(),800,now)==null&&Cash()==800,"pending evacuation blocks repair without charging");q.NativeHealth=500;q.CacheHealth=500;
    var can=new ItemsData{DataId="char_"+actor,Location="inventory",SlotId=0,ItemId=2,ItemCount=1,ItemData=""};can.AutoId=db.InsertWithInt32Identity(can);
    try
    {
        var g=new GasCanSnapshot{ActorUuid=actor,Login=login,Name=name,Target=MechanicTargetKind.Personal,VehicleId=car,Plate=plate,Model="adder",VehicleOwner=owner,KeyNum=4,Fuel=20,MaxFuel=100,Source=can};
        Check(GasCanStore.Consume(db,g,Guid.NewGuid(),now)==null&&db.ItemsData.Single(i=>i.AutoId==can.AutoId).ItemCount==1&&Car().Fuel==20,"pending evacuation blocks gas can without item loss");
    }
    finally{db.ItemsData.Where(i=>i.AutoId==can.AutoId).Delete();}

    paid.Receipt.DestinationPosition+="x";Check(!VehicleEvacStore.MarkPublished(db,paid.Receipt),"wrong destination acknowledgment rejected");paid.Receipt.DestinationPosition=paid.Receipt.DestinationPosition[..^1];
    Check(VehicleEvacStore.MarkPublished(db,paid.Receipt)&&!VehicleEvacStore.MarkPublished(db,paid.Receipt)&&Move(op,800)==null,"exact ack and replay rejection");
    q.CacheHealth=1000;q.NativeHealth=1000;q.GarageBaseType=-1;
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.Type,-1).Update();
    ev.Destination=VehicleEvacDestination.Parking;ev.Slot=-1;ev.Dimension=0;ev.Z=30.3f;ev.X=101;
    Check(Move(Guid.NewGuid(),800)==null&&Cash()==800,"forged parking destination rejected by persisted geometry");ev.X=100;
    var park=Move(Guid.NewGuid(),800);
    Check(park!=null&&Cash()==600&&Car().Position==park.Receipt.DestinationPosition&&Car().Rotation==park.Receipt.DestinationRotation,"exact outdoor parking destination persisted");
    Check(VehicleEvacStore.MarkPublished(db,park.Receipt),"parking ack once");
    ev.SourceX=100;ev.SourceY=200;ev.SourceZ=30.3f;
    Check(Move(Guid.NewGuid(),600)==null&&Cash()==600,"already at parking rejects");
    q.Air=true;q.GarageId=0;ev.Destination=VehicleEvacDestination.Air;ev.X=400;ev.Y=200;ev.Z=10;
    Check(Move(Guid.NewGuid(),600)==null&&Cash()==600,"unowned aircraft denied");
    db.Vehicles.Where(v=>v.AutoId==car).Set(v=>v.Holder,name).Set(v=>v.Health,0).Update();q.Vehicle.Owner=name;q.CacheHealth=0;q.NativeHealth=0;
    var air=Move(Guid.NewGuid(),600);
    Check(air!=null&&Cash()==400&&Car().Health==1000&&Car().Fuel==20&&Car().Position==air.Receipt.DestinationPosition,"owner air evacuation preserves repair and fuel");
    Check(VehicleEvacStore.MarkPublished(db,air.Receipt),"air ack once");
    // Public parking is not a private garage or aircraft alias. The caller
    // must supply the trusted immutable, explicitly enabled site configuration.
    const string parkingJson = """{"enabled":true,"useEvacuationFee":true,"sites":[{"id":7,"name":"Test Lot","x":400,"y":400,"z":30,"heading":90,"pads":[{"id":1,"x":410,"y":410,"z":30,"heading":0},{"id":2,"x":420,"y":410,"z":30,"heading":90}]}]}""";
    Check(VehicleEvacStore.PublicSchemaReady(db),"public receipt schema exact migrated checks");
    var layout=PublicParkingLayout.Parse(parkingJson);
    var disabledLayout=PublicParkingLayout.Parse("""{"enabled":false,"useEvacuationFee":false,"sites":[]}""");
    Check(layout.Enabled&&!disabledLayout.Enabled,"public parking emits enabled layout only with explicit configuration");
    bool invalidLayout=false;
    try{PublicParkingLayout.Parse(parkingJson.Replace("\"x\":420","\"x\":410"));}catch(ArgumentException){invalidLayout=true;}
    Check(invalidLayout,"overlapping public pads rejected");
    q.Air=false;q.NativeHealth=1000;q.CacheHealth=1000;q.HouseId=null;q.HouseOwner=null;q.Roommates=null;q.GarageSlots=null;q.GarageId=0;q.GarageBaseType=0;q.GarageUpgrade=0;
    ev.Destination=VehicleEvacDestination.PublicParking;ev.Dimension=0;ev.Slot=-1;ev.PublicSite=7;ev.PublicPad=1;ev.X=410;ev.Y=410;ev.Z=30;ev.Heading=0;ev.SourceX=100;ev.SourceY=200;ev.SourceZ=30;
    var publicOp=Guid.NewGuid();
    VehicleEvacResult PublicMove(Guid? operation=null,int cash=400,PublicParkingLayout configured=null,int fee=200)=>
      VehicleEvacStore.Settle(db,ev,operation??publicOp,cash,now,configured??layout,fee);
    bool PublicUnchanged()=>Cash()==400&&Car().Position==air.Receipt.DestinationPosition&&!db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==publicOp.ToString("N"));
    Check(VehicleEvacStore.Settle(db,ev,publicOp,400,now)==null&&PublicUnchanged(),"public delivery requires trusted configuration");
    Check(PublicMove(configured:disabledLayout)==null&&PublicUnchanged(),"disabled public service rejects before cash");
    q.Vehicle.Owner=owner;Check(PublicMove()==null&&PublicUnchanged(),"foreign public vehicle denied");q.Vehicle.Owner=name;
    q.HouseId=house.ToString();Check(PublicMove()==null&&PublicUnchanged(),"public delivery rejects house privilege alias");q.HouseId=null;
    ev.PublicPad=2;Check(PublicMove()==null&&PublicUnchanged(),"mismatched configured pad cannot debit");ev.PublicPad=1;
    ev.X=411;Check(PublicMove()==null&&PublicUnchanged(),"unconfigured destination denied");ev.X=410;
    ev.SourceDimension=1;Check(PublicMove()==null&&PublicUnchanged(),"private source dimension rejected");ev.SourceDimension=0;
    Check(PublicMove(cash:399)==null&&PublicMove(fee:201)==null&&PublicUnchanged(),"stale wallet or quote rejected");
    q.CacheHealth=0;Check(PublicMove()==null&&PublicUnchanged(),"destroyed vehicle needs separate recovery");q.CacheHealth=1000;
    string publicToken=publicOp.ToString("N");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON vehicle_evac_receipts FOR EACH ROW BEGIN IF NEW.operation='{publicToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced public receipt failure'; END IF; END");
    try{bool failed=false;try{PublicMove();}catch(Exception){failed=true;}Check(failed&&PublicUnchanged(),"public receipt failure rolls back cash and position");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var publicRace=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return VehicleEvacStore.Settle(conn,ev,publicOp,400,now,layout,200);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var publicPaid=publicRace.Single(r=>r!=null);
    Check(publicPaid!=null&&Cash()==200&&Car().Position==publicPaid.Receipt.DestinationPosition&&Car().Rotation==publicPaid.Receipt.DestinationRotation&&publicPaid.Receipt.GarageId==0&&publicPaid.Receipt.Destination==(int)VehicleEvacDestination.PublicParking,"exact owner public delivery settles once in existing receipt");
    Check(PublicMove(Guid.NewGuid(),200)==null&&Cash()==200,"pending delivery blocks another charge");
    Check(VehicleEvacStore.MarkPublished(db,publicPaid.Receipt)&&!VehicleEvacStore.MarkPublished(db,publicPaid.Receipt)&&PublicMove(publicOp,200)==null&&Cash()==200,"public acknowledgement exact and replay blocked");
    // Check constraints themselves must reject mode 5 and malformed mode 4.
    bool BadReceipt(Action<VehicleEvacReceipt> mutate)
    {
        var receipt=publicPaid.Receipt;
        var clone=System.Text.Json.JsonSerializer.Deserialize<VehicleEvacReceipt>(System.Text.Json.JsonSerializer.Serialize(receipt));
        clone.Operation=Guid.NewGuid().ToString("N");mutate(clone);
        try{db.Insert(clone);return false;}catch(MySql.Data.MySqlClient.MySqlException){return true;}catch(MySqlConnector.MySqlException){return true;}
    }
    Check(BadReceipt(r=>r.Destination=5),"unknown receipt mode 5 DB constraint");
    Check(BadReceipt(r=>r.GarageId=garage),"public mode cannot alias garage DB constraint");
    Check(BadReceipt(r=>r.Dimension=1)&&BadReceipt(r=>r.Slot=0)&&BadReceipt(r=>r.PositionAfter=""),"public mode dimension/slot/position DB constraints");


}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<VehicleEvacReceipt>().Where(r=>r.Actor==actor).Delete();
    db.Houses.Where(h=>h.Id==house.ToString()).Delete();db.Garages.Where(g=>g.Id==garage).Delete();db.Vehicles.Where(v=>v.AutoId==car).Delete();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} vehicle evacuation checks passed");
