using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(VehicleRepairStore.NeedsRepair(0,1000)&&VehicleRepairStore.NeedsRepair(1000,0)&&!VehicleRepairStore.NeedsRepair(500,1000),"preserve destroyed repair condition");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="VR"+Guid.NewGuid().ToString("N")[..8],login=tag+"repair",name=tag+"_User",owner=tag+"_Owner";
var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',100,'','[]',0)",new DataParameter("first",tag));int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string plate=("VR"+tag[^6..]).ToUpperInvariant();
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=0,Fuel=45,Components="{}",Tag="",Keynum=4});
int garage=Random.Shared.Next(2000000,20000000),house=garage+1;
string slots=$"{{\"0\":{car}}}",residents="{\""+name+"\":{\"isPark\":true,\"isFurniture\":false}}";
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=slots});
db.Insert(new Houses{Id=house.ToString(),Owner=owner,Type=1,Garage=garage,Position="{}",Price=10000,Roommates=residents});
var q=new VehicleRepairSnapshot{Actor=actor,Login=login,Name=name,Price=10,CacheHealth=0,NativeHealth=0,Fuel=20,Capacity=100,
    Vehicle=new AdminClearVehicleSnapshot{Id=car,Number=plate,Owner=owner,Model="adder",KeyNum=4},HouseId=house.ToString(),HouseOwner=owner,Roommates=residents,GarageId=garage,GarageBaseType=0,GarageUpgrade=-1,GarageSlots=slots};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money.Value;
Vehicles Car()=>db.Vehicles.Single(v=>v.AutoId==car);
bool Unchanged()=>Cash()==100&&Car().Fuel==45&&Car().Health==0&&!db.GetTable<VehicleRepairReceipt>().Any(r=>r.Operation==token);
VehicleRepairResult Repair(Guid? operation=null,int cash=100)=>VehicleRepairStore.Repair(db,q,operation??op,cash,now);
try
{
    Check(VehicleRepairStore.Valid(q)&&Unchanged(),"exact shared house resident and assigned slot allowed");
    q.Roommates="{}";Check(!VehicleRepairStore.Valid(q)&&Repair()==null&&Unchanged(),"nonresident cannot repair");q.Roommates=residents;
    q.GarageSlots="{}";Check(!VehicleRepairStore.Valid(q)&&Repair()==null&&Unchanged(),"unassigned foreign vehicle denied");q.GarageSlots=slots;
    q.Air=true;q.GarageId=0;Check(!VehicleRepairStore.Valid(q)&&Repair()==null&&Unchanged(),"arbitrary aircraft owner denied");q.Air=false;q.GarageId=garage;
    Check(Repair(cash:9)==null&&Repair(cash:99)==null&&Unchanged(),"insufficient and stale cash rejected");
    db.Houses.Where(h=>h.Id==q.HouseId).Set(h=>h.Roommates,"{}").Update();Check(Repair()==null&&Unchanged(),"persisted resident revoked");db.Houses.Where(h=>h.Id==q.HouseId).Set(h=>h.Roommates,residents).Update();
    db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,"{}").Update();Check(Repair()==null&&Unchanged(),"persisted assigned slot removed");db.Garages.Where(g=>g.Id==garage).Set(g=>g.CarSlots,slots).Update();
    q.Vehicle.KeyNum++;Check(Repair()==null&&Unchanged(),"stale exact vehicle key");q.Vehicle.KeyNum--;
    int ticket=db.InsertWithInt32Identity(new Vehicletickets{VehAutoId=car,VehNumber=plate,Model="adder",HolderName=owner,PolicName="Test",Text="Test",Link="",Time=now,Price=100,IsEvac=true,Type=0});
    try{Check(Repair()==null&&Unchanged(),"active impound rejects");}finally{db.Vehicleticket.Where(t=>t.AutoId==ticket).Delete();}
    string pending=Guid.NewGuid().ToString("N");
    db.Insert(new GasCanReceipt{Operation=pending,Actor=actor+1,Target=1,VehicleId=car,Plate=plate,Model="adder",SourceId=1,SourceLocation="inventory",SourceSlot=0,SourceData="",CountBefore=1,CountAfter=0,FuelBefore=20,FuelAfter=35,PersistedFuelBefore=45,Created=now});
    try{Check(Repair()==null&&Unchanged(),"pending gas can for different occupant blocks exact asset");}
    finally{db.GetTable<GasCanReceipt>().Where(r=>r.Operation==pending).Delete();}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON vehicle_repair_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced repair receipt failure'; END IF; END");
    try{bool failed=false;try{Repair();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back cash health and fuel");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return VehicleRepairStore.Repair(conn,q,op,100,now);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var paid=race.Single(r=>r!=null);
    Check(paid.Receipt.Price==10&&paid.Receipt.HealthAfter==1000&&paid.Receipt.Fuel==20&&Cash()==90&&Car().Health==1000&&Car().Fuel==20,"one exact repair and paid asset state");
    Check(VehicleRepairStore.HasPending(db,actor,0,"OTHER")&&VehicleRepairStore.HasPending(db,actor+1,car,plate),"pending actor and asset");
    Check(Repair(Guid.NewGuid(),90)==null,"pending native blocks new repair");
    var can=new ItemsData{DataId="char_"+actor,Location="inventory",SlotId=0,ItemId=2,ItemCount=1,ItemData=""};can.AutoId=db.InsertWithInt32Identity(can);
    try
    {
        var g=new GasCanSnapshot{ActorUuid=actor,Login=login,Name=name,Target=MechanicTargetKind.Personal,VehicleId=car,Plate=plate,Model="adder",VehicleOwner=owner,KeyNum=4,Fuel=20,MaxFuel=100,Source=can};
        Check(GasCanStore.Consume(db,g,Guid.NewGuid(),now)==null&&db.ItemsData.Single(i=>i.AutoId==can.AutoId).ItemCount==1&&Car().Fuel==20,"pending repair blocks gas can without item loss");
    }
    finally{db.ItemsData.Where(i=>i.AutoId==can.AutoId).Delete();}

    paid.Receipt.Fuel++;Check(!VehicleRepairStore.MarkPublished(db,paid.Receipt),"wrong acknowledgment rejected");paid.Receipt.Fuel--;
    Check(VehicleRepairStore.MarkPublished(db,paid.Receipt)&&!VehicleRepairStore.MarkPublished(db,paid.Receipt)&&Repair(op,90)==null,"exact ack and replay rejection");
    q.NativeHealth=1000;q.CacheHealth=1000;
    Check(!VehicleRepairStore.Valid(q)&&Repair(Guid.NewGuid(),90)==null&&Cash()==90,"healthy vehicle not charged again");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<VehicleRepairReceipt>().Where(r=>r.Actor==actor).Delete();
    db.Houses.Where(h=>h.Id==house.ToString()).Delete();db.Garages.Where(g=>g.Id==garage).Delete();db.Vehicles.Where(v=>v.AutoId==car).Delete();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} vehicle repair checks passed");
