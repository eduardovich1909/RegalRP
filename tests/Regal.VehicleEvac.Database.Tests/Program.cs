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
// Owner-provided placement; synthetic settlement data, no GTA involved.
const string ownerParkingJson="""{"enabled":true,"useEvacuationFee":false,"sites":[{"id":1,"name":"Городской автосервис парковки","x":103.262474,"y":-1074.3889,"z":29.192327,"heading":330.939991,"maxPadDistance":60,"fee":100,"pads":[{"id":1,"x":162.27756,"y":-1081.1498,"z":28.585945,"heading":0.82167935}]}]}""";
bool RejectLayout(string json){try{PublicParkingLayout.Parse(json);return false;}catch(ArgumentException){return true;}}
var ownerLayout=PublicParkingLayout.Parse(ownerParkingJson);var ownerSite=ownerLayout.Find(1);var ownerPad=ownerSite.Pads.Single().Position;
var qPoint=ownerSite.Booth;
Check(qPoint.ContainsInteraction(qPoint.X,qPoint.Y,qPoint.Z)&&qPoint.ContainsInteraction(qPoint.X+1.9f,qPoint.Y,qPoint.Z-1.2f),"exact booth server geometry accepts standing player and terrain offset");
Check(!qPoint.ContainsInteraction(qPoint.X+2.01f,qPoint.Y,qPoint.Z)&&!qPoint.ContainsInteraction(qPoint.X,qPoint.Y,qPoint.Z+1.51f)&&!qPoint.ContainsInteraction(qPoint.X,qPoint.Y,float.NaN),"booth geometry rejects distant, wrong elevation and nonfinite positions");
var configDirectory=new DirectoryInfo(Directory.GetCurrentDirectory());
while(configDirectory!=null&&!File.Exists(Path.Combine(configDirectory.FullName,"settings","public-parking.json")))configDirectory=configDirectory.Parent;
Check(configDirectory!=null,"owner configuration is present in installation package");
var configuredOwnerLayout=PublicParkingLayout.Parse(File.ReadAllText(Path.Combine(configDirectory.FullName,"settings","public-parking.json")));
var configuredOwnerSite=configuredOwnerLayout.Find(1);var configuredOwnerPad=configuredOwnerSite.Pads.Single().Position;
Check(configuredOwnerLayout.Enabled&&configuredOwnerLayout.FeeFor(1,250)==100&&configuredOwnerSite.MaxPadDistance==60&&
    configuredOwnerSite.Booth.X==ownerSite.Booth.X&&configuredOwnerSite.Booth.Y==ownerSite.Booth.Y&&configuredOwnerSite.Booth.Z==ownerSite.Booth.Z&&configuredOwnerSite.Booth.Heading==ownerSite.Booth.Heading&&
    configuredOwnerPad.X==ownerPad.X&&configuredOwnerPad.Y==ownerPad.Y&&configuredOwnerPad.Z==ownerPad.Z&&configuredOwnerPad.Heading==ownerPad.Heading,"actual enabled owner config parses exact coordinates and $100 tariff");
Check(ownerSite.Booth.Distance(ownerPad.X,ownerPad.Y,ownerPad.Z)>59.4&&ownerSite.Booth.Distance(ownerPad.X,ownerPad.Y,ownerPad.Z)<60,"owner-approved 59.4m geometry accepted with explicit configured radius");
string ChangeLayout(Action<System.Text.Json.Nodes.JsonNode> change){var node=System.Text.Json.Nodes.JsonNode.Parse(ownerParkingJson);change(node);return node.ToJsonString();}
Check(RejectLayout(ChangeLayout(n=>n["sites"][0].AsObject().Remove("maxPadDistance")))&&RejectLayout(ChangeLayout(n=>n["sites"][0]["maxPadDistance"]=59)),"old default radius and explicit shorter radius deny distant pad");
Check(RejectLayout(ChangeLayout(n=>n["sites"][0]["maxPadDistance"]=0))&&RejectLayout(ChangeLayout(n=>n["sites"][0]["maxPadDistance"]=1e40))&&RejectLayout(ChangeLayout(n=>n["sites"][0]["pads"][0]["z"]=24)),"invalid radius and excessive elevation rejected");
Check(RejectLayout(ChangeLayout(n=>{n["sites"][0]["pads"][0]["x"]=104;n["sites"][0]["pads"][0]["y"]=-1074.3889;})),"minimum booth clearance retained");
const string owner2="""{"id":2,"name":"Second","x":164,"y":-1074.3889,"z":29.192327,"heading":0,"maxPadDistance":60,"fee":100,"pads":[{"id":1,"x":175,"y":-1074.3889,"z":29.192327,"heading":0}]}""";
Check(RejectLayout(ChangeLayout(n=>{n["sites"][0]["pads"][0]["x"]=164;n["sites"][0]["pads"][0]["y"]=-1075;n["sites"][0]["pads"][0]["z"]=29.192327;n["sites"][0]["maxPadDistance"]=65;n["sites"].AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse(owner2));})),"remote pad cannot overlap another configured booth");
var testAsset=new VehicleRepairSnapshot{Actor=1,Login="test",Name="Owner_User",Price=100,CacheHealth=1000,NativeHealth=1000,Fuel=25,Capacity=50,Vehicle=new AdminClearVehicleSnapshot{Id=1,Number="TEST1",Owner="Owner_User",Model="adder",KeyNum=1}};
var ownerTarget=new VehicleEvacSnapshot{Asset=testAsset,Destination=VehicleEvacDestination.PublicParking,Dimension=0,Slot=-1,PublicSite=1,PublicPad=1,X=ownerPad.X,Y=ownerPad.Y,Z=ownerPad.Z,Heading=ownerPad.Heading,SourceX=100,SourceY=200,SourceZ=30,SourceDimension=0};
Check(VehicleEvacStore.Valid(ownerTarget,ownerLayout,250)&&VehicleEvacStore.Valid(ownerTarget,ownerLayout,0),"exact owner $100 tariff independent of global evacuation fee");
Check(RejectLayout(ChangeLayout(n=>n["sites"][0].AsObject().Remove("fee")))&&RejectLayout(ChangeLayout(n=>n["sites"][0]["fee"]=0))&&RejectLayout(ChangeLayout(n=>n["sites"][0]["fee"]=-1)),"enabled site requires positive exact fee or explicit legacy opt-in");
testAsset.Price=101;Check(!VehicleEvacStore.Valid(ownerTarget,ownerLayout,250),"incorrect quote amount denied");testAsset.Price=100;
var changedFeeLayout=PublicParkingLayout.Parse(ChangeLayout(n=>n["sites"][0]["fee"]=101));
Check(!VehicleEvacStore.Valid(ownerTarget,changedFeeLayout,250),"stale configured fee quote denied");
var fallbackLayout=PublicParkingLayout.Parse(ChangeLayout(n=>{n["sites"][0].AsObject().Remove("fee");n["useEvacuationFee"]=true;}));
testAsset.Price=250;Check(VehicleEvacStore.Valid(ownerTarget,fallbackLayout,250)&&!VehicleEvacStore.Valid(ownerTarget,fallbackLayout,251),"legacy explicit evacuation fee opt-in still uses exact current amount");testAsset.Price=100;
testAsset.Vehicle.Owner="Other_User";Check(!VehicleEvacStore.Valid(ownerTarget,ownerLayout,250),"wrong owner denied");testAsset.Vehicle.Owner="Owner_User";
var inactive=PublicParkingLayout.Parse(ChangeLayout(n=>{n["enabled"]=false;n["useEvacuationFee"]=false;}));
Check(!inactive.Enabled&&inactive.Find(1)==null&&!VehicleEvacStore.Valid(ownerTarget,inactive,250),"configured but disabled service cannot authorize delivery");
ownerTarget.SourceX=ownerPad.X;ownerTarget.SourceY=ownerPad.Y;ownerTarget.SourceZ=ownerPad.Z;
Check(!VehicleEvacStore.Valid(ownerTarget,ownerLayout,250),"already occupying exact selected pad denied");
Check(PublicStoredVehicleModels.TryGetClass("t20",out int t20Class)&&t20Class==7&&!PublicStoredVehicleModels.TryGetClass("not_a_real_model",out _),"T20 exact packaged trusted class; unknown rejected");
var storedAsset=new VehicleRepairSnapshot{Actor=1,Login="test",Name="Owner_User",Price=100,CacheHealth=1000,NativeHealth=-1,Fuel=25,Capacity=150,Vehicle=new AdminClearVehicleSnapshot{Id=1,Number="TEST1",Owner="Owner_User",Model="t20",KeyNum=1}};
var storedTarget=new VehicleEvacSnapshot{Asset=storedAsset,Destination=VehicleEvacDestination.PublicStoredParking,Dimension=0,Slot=-1,PublicSite=1,PublicPad=1,X=ownerPad.X,Y=ownerPad.Y,Z=ownerPad.Z,Heading=ownerPad.Heading,SourceDimension=-1};
Check(VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored exact T20 owner, absent native, fixed $100 valid");
storedAsset.NativeHealth=1000;Check(!VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored route cannot alias a live native snapshot");storedAsset.NativeHealth=-1;
storedAsset.Vehicle.Owner="Other";Check(!VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored other owner denied");storedAsset.Vehicle.Owner="Owner_User";
storedAsset.Vehicle.Model="titan";Check(!VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored aircraft model denied even with spoofed Air flag");storedAsset.Vehicle.Model="t20";
storedAsset.Price=101;Check(!VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored wrong fee denied");storedAsset.Price=100;
Check(!VehicleEvacStore.Valid(storedTarget,inactive,250),"stored disabled service denied");
storedTarget.SourceDimension=0;Check(!VehicleEvacStore.Valid(storedTarget,ownerLayout,250),"stored explicit absent source dimension required");storedTarget.SourceDimension=-1;
if(args.SequenceEqual(new[]{"--layout-only"})){Console.WriteLine($"{checks} pure evacuation/owner-parking layout checks passed");return;}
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
    var legacyLayout=PublicParkingLayout.Parse(parkingJson);
    var layout=ownerLayout;
    var disabledLayout=PublicParkingLayout.Parse("""{"enabled":false,"useEvacuationFee":false,"sites":[]}""");
    Check(legacyLayout.Enabled&&layout.Enabled&&!disabledLayout.Enabled,"public parking emits enabled legacy and owner layout only with explicit configuration");
    bool invalidLayout=false;
    try{PublicParkingLayout.Parse(parkingJson.Replace("\"x\":420","\"x\":410"));}catch(ArgumentException){invalidLayout=true;}
    Check(invalidLayout,"overlapping public pads rejected");
    q.Air=false;q.NativeHealth=1000;q.CacheHealth=1000;q.HouseId=null;q.HouseOwner=null;q.Roommates=null;q.GarageSlots=null;q.GarageId=0;q.GarageBaseType=0;q.GarageUpgrade=0;
    ev.Destination=VehicleEvacDestination.PublicParking;ev.Dimension=0;ev.Slot=-1;q.Price=100;ev.PublicSite=1;ev.PublicPad=1;ev.X=ownerPad.X;ev.Y=ownerPad.Y;ev.Z=ownerPad.Z;ev.Heading=ownerPad.Heading;ev.SourceX=100;ev.SourceY=200;ev.SourceZ=30;
    var publicOp=Guid.NewGuid();
    VehicleEvacResult PublicMove(Guid? operation=null,int cash=400,PublicParkingLayout configured=null,int fee=200)=>
      VehicleEvacStore.Settle(db,ev,operation??publicOp,cash,now,configured??layout,fee);
    bool PublicUnchanged()=>Cash()==400&&Car().Position==air.Receipt.DestinationPosition&&!db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==publicOp.ToString("N"));
    Check(VehicleEvacStore.Settle(db,ev,publicOp,400,now)==null&&PublicUnchanged(),"public delivery requires trusted configuration");
    Check(PublicMove(configured:disabledLayout)==null&&PublicUnchanged(),"disabled public service rejects before cash");
    q.Vehicle.Owner=owner;Check(PublicMove()==null&&PublicUnchanged(),"foreign public vehicle denied");q.Vehicle.Owner=name;
    q.HouseId=house.ToString();Check(PublicMove()==null&&PublicUnchanged(),"public delivery rejects house privilege alias");q.HouseId=null;
    ev.PublicPad=2;Check(PublicMove()==null&&PublicUnchanged(),"mismatched configured pad cannot debit");ev.PublicPad=1;
    ev.X=ownerPad.X+1;Check(PublicMove()==null&&PublicUnchanged(),"unconfigured destination denied");ev.X=ownerPad.X;
    ev.SourceDimension=1;Check(PublicMove()==null&&PublicUnchanged(),"private source dimension rejected");ev.SourceDimension=0;
    Check(PublicMove(cash:399)==null&&PublicUnchanged(),"stale wallet rejected");
    q.Price=101;Check(PublicMove()==null&&PublicUnchanged(),"incorrect site price rejected");q.Price=100;
    Check(PublicMove(configured:changedFeeLayout)==null&&PublicUnchanged(),"stale configured site fee rejected");
    q.CacheHealth=0;Check(PublicMove()==null&&PublicUnchanged(),"destroyed vehicle needs separate recovery");q.CacheHealth=1000;
    string publicToken=publicOp.ToString("N");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON vehicle_evac_receipts FOR EACH ROW BEGIN IF NEW.operation='{publicToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced public receipt failure'; END IF; END");
    try{bool failed=false;try{PublicMove();}catch(Exception){failed=true;}Check(failed&&PublicUnchanged(),"public receipt failure rolls back cash and position");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var publicRace=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return VehicleEvacStore.Settle(conn,ev,publicOp,400,now,layout,200);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var publicPaid=publicRace.Single(r=>r!=null);
    Check(publicPaid!=null&&publicPaid.Receipt.Price==100&&Cash()==300&&Car().Position==publicPaid.Receipt.DestinationPosition&&Car().Rotation==publicPaid.Receipt.DestinationRotation&&publicPaid.Receipt.GarageId==0&&publicPaid.Receipt.Destination==(int)VehicleEvacDestination.PublicParking,"exact owner 59.4m public delivery charges $100 once in existing receipt");
    Check(PublicMove(Guid.NewGuid(),300)==null&&Cash()==300,"pending delivery blocks another charge");
    Check(VehicleEvacStore.MarkPublished(db,publicPaid.Receipt)&&!VehicleEvacStore.MarkPublished(db,publicPaid.Receipt)&&PublicMove(publicOp,300)==null&&Cash()==300,"public acknowledgement exact and replay blocked");
    // Check constraints themselves must reject mode 5 and malformed mode 4.
    bool BadReceipt(Action<VehicleEvacReceipt> mutate)
    {
        var receipt=publicPaid.Receipt;
        var clone=System.Text.Json.JsonSerializer.Deserialize<VehicleEvacReceipt>(System.Text.Json.JsonSerializer.Serialize(receipt));
        clone.Operation=Guid.NewGuid().ToString("N");mutate(clone);
        try{db.Insert(clone);return false;}catch(MySql.Data.MySqlClient.MySqlException){return true;}catch(MySqlConnector.MySqlException){return true;}
    }
    Check(BadReceipt(r=>r.Destination=6),"unknown receipt mode 6 DB constraint");
    Check(BadReceipt(r=>r.Destination=5),"stored mode cannot masquerade as live receipt");
    Check(BadReceipt(r=>r.GarageId=garage),"public mode cannot alias garage DB constraint");
    Check(BadReceipt(r=>r.Dimension=1)&&BadReceipt(r=>r.Slot=0)&&BadReceipt(r=>r.PositionAfter=""),"public mode dimension/slot/position DB constraints");
    // Stored owner-only delivery: exact coupon-like blank durable position,
    // no live native represented by the dedicated source mode, only one debit.
    Check(VehicleEvacStore.StoredPublicSchemaReady(db),"stored public schema exact migrated checks");
    q.Vehicle.Model="t20";db.Vehicles.Where(v=>v.AutoId==car).Set(v=>v.Model,"t20").Update();
    q.Price=100;q.NativeHealth=-1;q.CacheHealth=1000;q.Capacity=150;q.Fuel=20;
    ev.Destination=VehicleEvacDestination.PublicStoredParking;ev.SourceDimension=-1;ev.SourceX=ev.SourceY=ev.SourceZ=0;
    Guid storedOp=Guid.NewGuid();
    VehicleEvacResult StoredMove(Guid? operation=null,int cash=300,PublicParkingLayout configured=null)=>
        VehicleEvacStore.Settle(db,ev,operation??storedOp,cash,now,configured??ownerLayout,250);
    Check(!VehicleEvacStore.CanQuoteStored(db,q)&&StoredMove()==null&&Cash()==300,"stored quote and settlement reject nonempty durable source position");
    string orphanPosition=Car().Position,orphanRotation=Car().Rotation;
    bool OrphanUnchanged()=>Cash()==300&&Car().Position==orphanPosition&&Car().Rotation==orphanRotation&&Car().Fuel==20&&Car().Health==1000;
    bool Normalize(string position=null,string rotation=null,int cash=300)=>VehicleEvacStore.ReconcileOrphanedRoadLocation(db,q,cash,position??orphanPosition,rotation??orphanRotation);
    Check(!Normalize()&&OrphanUnchanged(),"orphan reconciliation cannot clear a car assigned to a garage");
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,"{}").Update();
    Check(!Normalize("{\"x\":1,\"y\":2,\"z\":3}")&&OrphanUnchanged(),"orphan mismatched saved location denied");
    Check(!Normalize(rotation:"")&&!Normalize(rotation:"malformed")&&OrphanUnchanged(),"orphan missing/malformed rotation denied");
    Check(!Normalize(cash:299)&&OrphanUnchanged(),"orphan stale actor balance denied without debit");
    q.NativeHealth=1000;Check(!Normalize()&&OrphanUnchanged(),"orphan live native sentinel denied");q.NativeHealth=-1;
    q.Vehicle.Owner=owner;Check(!Normalize()&&OrphanUnchanged(),"orphan wrong owner denied");q.Vehicle.Owner=name;
    q.Fuel=21;Check(!Normalize()&&OrphanUnchanged(),"orphan stale fuel denied");q.Fuel=20;
    string orphanGas=Guid.NewGuid().ToString("N");
    db.Insert(new GasCanReceipt{Operation=orphanGas,Actor=actor+1,Target=1,VehicleId=car,Plate=plate,Model="t20",SourceId=1,SourceLocation="inventory",SourceSlot=0,SourceData="",CountBefore=1,CountAfter=0,FuelBefore=20,FuelAfter=35,PersistedFuelBefore=20,Created=now});
    try{Check(!Normalize()&&OrphanUnchanged(),"orphan unresolved fuel receipt blocks reconciliation");}finally{db.GetTable<GasCanReceipt>().Where(r=>r.Operation==orphanGas).Delete();}
    var beforeOrphan=Car();
    int receiptsBefore=db.GetTable<VehicleEvacReceipt>().Count(r=>r.Actor==actor);
    Check(Normalize()&&Cash()==300&&Car().Position==""&&Car().Rotation==""&&Car().Health==beforeOrphan.Health&&Car().Fuel==beforeOrphan.Fuel&&
        Car().Dirt==beforeOrphan.Dirt&&Car().Components==beforeOrphan.Components&&Car().Keynum==beforeOrphan.Keynum&&Car().Holder==beforeOrphan.Holder&&
        db.GetTable<VehicleEvacReceipt>().Count(r=>r.Actor==actor)==receiptsBefore,"orphan T20 normalized into storage without payment or other asset changes");
    Check(!Normalize()&&Cash()==300&&Car().Position=="","orphan retry cannot clear a location again");
    // A real garage assignment must still prevent the existing paid offer.
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();
    bool StoredUnchanged()=>Cash()==300&&Car().Position==""&&Car().Rotation==""&&Car().Fuel==20&&!db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==storedOp.ToString("N"));
    Check(!VehicleEvacStore.CanQuoteStored(db,q)&&StoredMove()==null&&StoredUnchanged(),"stored quote and settlement reject assigned garage slot");
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,"{}").Update();
    Check(VehicleEvacStore.CanQuoteStored(db,q),"exact persisted blank owner T20 eligible for stored quote");
    Check(StoredMove(configured:inactive)==null&&StoredMove(cash:299)==null&&StoredUnchanged(),"stored wrong wallet and disabled service rejected");
    q.Vehicle.Owner=owner;Check(StoredMove()==null&&StoredUnchanged(),"stored wrong owner denied");q.Vehicle.Owner=name;
    q.Fuel=21;Check(StoredMove()==null&&StoredUnchanged(),"stored exact durable fuel baseline required");q.Fuel=20;
    q.Price=101;Check(StoredMove()==null&&StoredUnchanged(),"stored bad fee cannot debit");q.Price=100;
    string storedToken=storedOp.ToString("N");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON vehicle_evac_receipts FOR EACH ROW BEGIN IF NEW.operation='{storedToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced stored receipt failure'; END IF; END");
    try{bool failed=false;try{StoredMove();}catch(Exception){failed=true;}Check(failed&&StoredUnchanged(),"stored receipt failure rolls back cash and location");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var storedRace=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return VehicleEvacStore.Settle(conn,ev,storedOp,300,now,ownerLayout,250);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var storedPaid=storedRace.Single(r=>r!=null).Receipt;
    Check(Cash()==200&&storedPaid.Price==100&&storedPaid.Destination==5&&storedPaid.SourcePosition==""&&storedPaid.NativeHealthBefore==-1&&storedPaid.DbPositionBefore==""&&storedPaid.DbRotationBefore==""&&Car().Position==storedPaid.DestinationPosition&&Car().Rotation==storedPaid.DestinationRotation,"stored T20 exact $100 one-time debit and canonical destination");
    Check(!VehicleEvacStore.CanQuoteStored(db,q)&&StoredMove(Guid.NewGuid(),200)==null&&Cash()==200,"stored pending receipt blocks quote and second debit");
    Check(VehicleEvacStore.CanRecoverStored(db,storedPaid,q.Vehicle),"stored pending paid receipt exactly readback-verifiable");
    string conflictingGas=Guid.NewGuid().ToString("N");
    db.Insert(new GasCanReceipt{Operation=conflictingGas,Actor=actor+1,Target=1,VehicleId=car,Plate=plate,Model="t20",SourceId=1,SourceLocation="inventory",SourceSlot=0,SourceData="",CountBefore=1,CountAfter=0,FuelBefore=20,FuelAfter=35,PersistedFuelBefore=20,Created=now});
    try{Check(!VehicleEvacStore.CanRecoverStored(db,storedPaid,q.Vehicle),"startup stored recovery rejects conflicting native fuel writer");}finally{db.GetTable<GasCanReceipt>().Where(r=>r.Operation==conflictingGas).Delete();}
    storedPaid.DestinationPosition+="x";Check(!VehicleEvacStore.CanRecoverStored(db,storedPaid,q.Vehicle),"stored recovery forged receipt location rejected");storedPaid.DestinationPosition=storedPaid.DestinationPosition[..^1];
    Check(VehicleEvacStore.MarkPublished(db,storedPaid)&&!VehicleEvacStore.MarkPublished(db,storedPaid)&&!VehicleEvacStore.CanRecoverStored(db,storedPaid,q.Vehicle)&&StoredMove(storedOp,200)==null&&Cash()==200,"stored exact acknowledgement once, recovery/replay denied");



}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<VehicleEvacReceipt>().Where(r=>r.Actor==actor).Delete();
    db.Houses.Where(h=>h.Id==house.ToString()).Delete();db.Garages.Where(g=>g.Id==garage).Delete();db.Vehicles.Where(v=>v.AutoId==car).Delete();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} vehicle evacuation checks passed");
