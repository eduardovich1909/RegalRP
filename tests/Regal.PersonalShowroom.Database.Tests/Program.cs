using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(PersonalShowroomStore.TryStatePrice(301,15,out int price)&&price==346&&!PersonalShowroomStore.TryStatePrice(int.MaxValue,100,out _),"original state markup truncated without overflow");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");Check(FinanceLedgerStore.ConfigureCapture(db),"finance migration ready");var now=DateTime.Now;string tag="PS"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",number="Z"+Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int garage=10000000+Random.Shared.Next(1000000);string home=garage.ToString();
string owner="char_"+actor;var q=new PersonalShowroomQuote{Actor=actor,Login=login,Name=name,Route=2,Cash=1000,Rb=100,Price=346,Number=number,Model="adder",Components="{}",Air=false,AirModels=new[]{"akula"},Fleet=Array.Empty<PersonalShowroomAsset>(),InventorySlots=100,Inventory=Array.Empty<ItemsData>(),WarehouseReserved=Array.Empty<int>()};
var op=Guid.NewGuid();string fault=tag+"_fail";PersonalShowroomReceipt Buy()=>PersonalShowroomStore.Buy(db,q,op,now,FinanceLedgerStore.AppendShowroom);
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));
int Delta()=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE actor=@a AND source='vehicle-showroom'",new DataParameter("a",actor));
bool Clean()=>Events()==0&&db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&!db.Vehicles.Any(x=>x.Holder==name)&&!db.ItemsData.Any(x=>x.DataId==owner)&&!db.GetTable<PersonalShowroomReceipt>().Any(x=>x.Actor==actor);
try{
Check(PersonalShowroomStore.Valid(q)&&Clean(),"exact purchase fixture");
int nextId=db.Execute<int>("SELECT AUTO_INCREMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='vehicles'");
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{\"0\":"+nextId+"}"});
Check(Buy()==null&&Clean(),"orphan external garage identity blocks mint");db.Garages.Where(x=>x.Id==garage).Delete();
q.ReservedVehicleIds=new[]{db.Execute<int>("SELECT AUTO_INCREMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='vehicles'")};Check(Buy()==null&&Clean(),"stale cached identity reservation blocks mint");q.ReservedVehicleIds=Array.Empty<int>();
q.Cash--;Check(Buy()==null&&Clean(),"stale cash");q.Cash++;
q.Rb--;Check(Buy()==null&&Clean(),"stale RB");q.Rb++;
db.Insert(new ItemsData{DataId=owner,Location="inventory",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==1000,"stale inventory slot");db.ItemsData.Where(x=>x.DataId==owner).Delete();
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON personal_showroom_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back debit/vehicle/key");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='finance failure'; END IF; END");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"finance failure rolls back cash, vehicle, key and receipt");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return PersonalShowroomStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now,FinanceLedgerStore.AppendShowroom);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
Check(results.Count(x=>x!=null)==1,"concurrent stale purchase only one");var r=results.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==654&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Vehicles.Single(x=>x.Holder==name).AutoId==r.VehicleId&&db.ItemsData.Single(x=>x.AutoId==r.KeyId).ItemData==r.VehicleId+"_0"&&r.KeyLocation=="inventory","state cash exact asset+inventory key");
Check(Events()==1&&Delta()==-346,"cash showroom actual expense once");
Check(Buy()==null&&PersonalShowroomStore.HasPending(db,actor,login),"replay/pending scope denied");
db.ItemsData.Where(x=>x.AutoId==r.KeyId).Set(x=>x.ItemData,"wrong").Update();Check(!PersonalShowroomStore.Reconcile(db,r),"startup wrong key denies ACK");db.ItemsData.Where(x=>x.AutoId==r.KeyId).Set(x=>x.ItemData,r.VehicleId+"_0").Update();Check(PersonalShowroomStore.Reconcile(db,r)&&!PersonalShowroomStore.Reconcile(db,r),"startup exact once");
for(int i=1;i<100;i++)db.Insert(new ItemsData{DataId=owner,Location="inventory",SlotId=(short)i,ItemId=1,ItemCount=1,ItemData=""});
q.Inventory=db.ItemsData.Where(x=>x.DataId==owner&&x.Location=="inventory").ToArray();q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Cash=654;q.Route=3;q.Price=70;q.Number="Y"+number[1..];q.Model="adder";op=Guid.NewGuid();
r=Buy();Check(r!=null&&r.KeyLocation=="warehouse"&&db.Accounts.Single(x=>x.Login==login).Redbucks==30&&db.Characters.Single(x=>x.Uuid==actor).Money==654&&db.ItemsData.Single(x=>x.AutoId==r.KeyId).DataId=="warehouse_"+actor,"full inventory premium exact warehouse key");
Check(PersonalShowroomStore.Reconcile(db,r),"premium recovery");
Check(Events()==1&&Delta()==-346,"RB purchase and native recovery add no dollar event");
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=home,Owner=name,Type=2,Position="{}",Price=300,Garage=garage,Roommates="{}",Locked=0});
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Cash=654;q.Rb=30;q.Route=2;q.Price=100;q.Number="X"+number[1..];q.HouseId=home;q.GarageId=garage;q.GarageBaseType=0;q.GarageUpgrade=-1;q.GarageSlots="{}";op=Guid.NewGuid();
Check(Buy()==null,"base garage cap rejects full owner fleet");
q.GarageUpgrade=1;Check(Buy()==null,"stale persisted upgrade denies extra vehicle");
db.Garages.Where(x=>x.Id==garage).Set(x=>x.Upgraded,1).Update();
r=Buy();Check(r!=null&&r.GarageSlot==0&&AdminClearVehicleStore.ParseSlots(db.Garages.Single(x=>x.Id==garage).CarSlots)[0]==r.VehicleId&&db.Characters.Single(x=>x.Uuid==actor).Money==554,"effective upgraded capacity atomically reserves exact garage slot");
db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,"{}").Update();Check(!PersonalShowroomStore.Reconcile(db,r),"startup stale garage slot denies ACK");
db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,r.GarageSlots).Update();Check(PersonalShowroomStore.Reconcile(db,r),"exact garage proof");
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Cash=554;q.Model="akula";q.Number="W"+number[1..];q.Air=true;q.HouseId=null;q.GarageId=-1;q.GarageBaseType=-1;q.GarageUpgrade=-1;q.GarageSlots=null;op=Guid.NewGuid();
r=Buy();Check(r!=null&&r.Air&&r.GarageId==-1&&r.GarageSlot==-1&&db.Characters.Single(x=>x.Uuid==actor).Money==454&&PersonalShowroomStore.Reconcile(db,r),"aircraft retains exception at full owner garage");
Check(Events()==3&&Delta()==-546,"cash vehicle and aircraft exact cumulative expense");
Console.WriteLine($"{checks} personal showroom checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<PersonalShowroomReceipt>().Where(x=>x.Actor==actor).Delete();db.Execute("DELETE FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));db.ItemsData.Where(x=>x.DataId==owner||x.DataId=="warehouse_"+actor).Delete();db.Vehicles.Where(x=>x.Holder==name).Delete();db.Houses.Where(x=>x.Id==home).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
