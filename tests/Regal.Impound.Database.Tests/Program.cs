using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
using System.Text.Json;

if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
var tag="orggov_"+Guid.NewGuid().ToString("N")[..12];
int checks=0;
void Check(bool v,string label){if(!v)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
string empty="[]",ranks="{\"2\":{\"Name\":\"Driver\",\"Salary\":0,\"MaxScore\":0,\"Access\":[]}}",departments="{}";
using var db=new ServerBD("MainDB");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Org','Seller',1000,'','[]',0)");
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
var now=DateTime.Now;
var account=new Accounts{Login=tag,Email=tag+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,
    Promocodes="[]",Bonuscodes="[]",Viplvl=3,Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",
    @case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
db.Insert(account);
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+1,Name="TestOrg",Ranks=ranks,Departments=departments,Status=1});
int otherOrg=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+2,Name="OtherOrg",Ranks=ranks,Departments=departments,Status=1});
const string number="OGV001A",other="OGV002A";
Check(!db.Orgranks.Any(m=>m.Uuid==actor||m.Id==org||m.Id==otherOrg)&&
    !db.Orgvehicles.Any(v=>v.Organization==org||v.Organization==otherOrg||v.Number==number||v.Number==other)&&
    PurchaseStore.CountPlateVehicles(db,number)==0&&PurchaseStore.CountPlateItems(db,number)==0&&OrgVehicleGovSaleStore.EmptyTrunk(db,number),
    "isolated organization fixture has no dangling membership, vehicle or plate references");
var membership=new Orgranks{Uuid=actor,Name="Org_Seller",Id=org,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now};
db.Insert(membership);
var vehicle=new Orgvehicles{Organization=org,Number=number,Model="adder",Position=0,Rank=2,Components="{}",Dirt=0,Petrol=100};
db.Insert(vehicle);
db.Insert(new Orgvehicles{Organization=otherOrg,Number=other,Model="neon",Position=0,Rank=0,Components="{}",Dirt=0,Petrol=100});
var s=new OrgVehicleGovSaleSnapshot{Uuid=actor,Login=tag,ActorName="Org_Seller",OrgId=org,OwnerUuid=actor+1,OrgStatus=true,
    MemberRank=2,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,Ranks=ranks,Departments=departments,Joined=now,
    Number=number,Model="adder",Slot=0,VehicleRank=2,MarketPrice=1000,Vip=3,Amount=500};
int personal=db.InsertWithInt32Identity(new Vehicles{Number="IP83A",Holder="Org_Seller",Model="adder",Keynum=2,Fuel=40,Dirt=1f,Health=1000,Components="{}",Tag="",Position="",Rotation=""});
var car=new AdminClearVehicleSnapshot{Id=personal,Owner="Org_Seller",Number="IP83A",Model="adder",KeyNum=2};
Vehicletickets Fine(bool evac,bool family=false)
{
 var row=new Vehicletickets{VehAutoId=family?0:personal,VehNumber=family?number:car.Number,Model="adder",HolderAutoId=family?org:actor,HolderName=family?"TestOrg":"Org_Seller",PolicAutoId=1,PolicName="Test_Police",Text="Test",Link="",Time=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond)),Price=100,IsEvac=evac,Type=(sbyte)(family?1:0)};
 row.AutoId=db.InsertWithInt32Identity(row);return row;
}
var first=Fine(false);var second=Fine(true);var third=Fine(true);var orgTicket=Fine(true,true);
var q=new ImpoundQuote{Actor=actor,Login=tag,Name="Org_Seller",Ticket=first,Car=car,Cash=1000,Fuel=40,Dirt=1f,Health=1000};
ImpoundReceipt Pay()=>ImpoundStore.Pay(db,q,Guid.NewGuid(),now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==1000&&!db.Vehicleticket.Single(x=>x.AutoId==first.AutoId).Toggled;
try{
Check(ImpoundStore.WillRelease(false,0)==false&&ImpoundStore.WillRelease(true,1)==false&&ImpoundStore.WillRelease(true,0),"ordinary fine and remaining evacuation never spawn");
q.Cash=99;Check(Pay()==null&&Clean(),"insufficient funds denied");q.Cash=1000;
q.Ticket.Price=1;Check(Pay()==null&&Clean(),"stale exact price denied");q.Ticket.Price=100;
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON impound_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Pay();}catch{failed=true;}Check(failed&&Clean(),"receipt failure rolls back charge and ticket");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return ImpoundStore.Pay(d,q,Guid.NewGuid(),now);})));
Check(race.Count(x=>x!=null)==1,"same ticket concurrent once");var r=race.Single(x=>x!=null);
Check(r.Destination==0&&r.CashAfter==900&&db.Vehicleticket.Single(x=>x.AutoId==first.AutoId).Toggled&&ImpoundStore.Reconcile(db,r),"ordinary fine toggled and wallet debit, no spawn");
q.Ticket=second;q.Cash=900;r=Pay();Check(r!=null&&r.Destination==0&&ImpoundStore.Reconcile(db,r),"first of two evacuation fines no release");
q.Ticket=third;q.Cash=800;q.Destination=1;q.Position="{\"x\":1,\"y\":2,\"z\":3}";q.Rotation="{\"x\":0,\"y\":0,\"z\":90}";
r=Pay();Check(r!=null&&r.Destination==1&&r.CashAfter==700&&db.Vehicles.Single(x=>x.AutoId==personal).Position==q.Position,"last personal evacuation commits exact road pose and cash");
var late=Fine(true);try{Check(!ImpoundStore.VerifyCommitted(db,r),"competing active impound denies stale release recovery");}finally{db.Vehicleticket.Where(x=>x.AutoId==late.AutoId).Delete();}
Check(AdminClearVehicleStore.PendingGarageSlot(db,personal),"pending impound prevents exact asset plate/admin/garage mutation");
Check(Pay()==null&&ImpoundStore.Reconcile(db,r)&&!ImpoundStore.Reconcile(db,r),"last ticket replay denied and readback exact");
q.Ticket=orgTicket;q.Cash=700;q.Car=null;q.Org=s;q.Destination=3;q.GarageId=0;q.Slot=0;q.Dimension=500000+org;q.Fuel=100;q.Dirt=0;q.Health=1000;
s.MemberRank=1;Check(Pay()==null,"organization rank below fleet denied");s.MemberRank=2;
r=Pay();Check(r!=null&&r.Destination==3&&r.CashAfter==600&&ImpoundStore.Reconcile(db,r),"organization exact member and assigned fleet release");
int house=1700000+actor,garage=house+1,bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=0});
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('ImpoundOther','User',0,'','[]',0)");int holderId=db.Execute<int>("SELECT LAST_INSERT_ID()");
string rooms="{\"ImpoundOther_User\":{\"isPark\":true}}",slots=$"{{\"0\":{personal}}}";
db.Insert(new Houses{Id=house.ToString(),Owner="Org_Seller",Type=2,Position="{}",Price=100,Garage=garage,Bank=bank,Roommates=rooms,Locked=0,Healkit=0,Alarm=0});
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=slots});
db.Vehicles.Where(x=>x.AutoId==personal).Set(x=>x.Holder,"ImpoundOther_User").Update();var shared=Fine(true);
db.Vehicleticket.Where(x=>x.AutoId==shared.AutoId).Set(x=>x.HolderName,"ImpoundOther_User").Set(x=>x.HolderAutoId,holderId).Update();shared.HolderName="ImpoundOther_User";shared.HolderAutoId=holderId;car.Owner="ImpoundOther_User";
try{
q.Org=null;q.Car=car;q.Ticket=shared;q.Cash=600;q.Destination=2;q.HouseId=house;q.HomeOwner="Org_Seller";q.Rooms="{}";q.GarageId=garage;q.BaseType=0;q.Upgrade=-1;q.Slot=0;q.Slots=slots;q.Dimension=123456;q.Fuel=40;q.Dirt=1f;q.Health=1000;
Check(Pay()==null,"stale household snapshot cannot pay shared vehicle");
q.Rooms=rooms;shared.HolderAutoId=actor;Check(Pay()==null,"stale immutable holder id denied");shared.HolderAutoId=holderId;r=Pay();Check(r!=null&&r.Destination==2&&r.CashAfter==500&&string.IsNullOrEmpty(db.Vehicles.Single(x=>x.AutoId==personal).Position),"legitimate shared vehicle exact assigned interior release");
db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Roommates,"{}").Update();Check(!ImpoundStore.VerifyCommitted(db,r),"revoked resident denies stale interior recovery");db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Roommates,rooms).Update();
Check(ImpoundStore.Reconcile(db,r),"exact household slot recovery");
}finally{db.Vehicleticket.Where(x=>x.AutoId==shared.AutoId).Delete();db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Characters.Where(x=>x.Uuid==holderId).Delete();}
Console.WriteLine($"{checks} impound database checks passed.");
}finally{db.GetTable<ImpoundReceipt>().Where(x=>x.Actor==actor).Delete();db.Vehicleticket.Where(x=>x.AutoId==first.AutoId||x.AutoId==second.AutoId||x.AutoId==third.AutoId||x.AutoId==orgTicket.AutoId).Delete();db.Vehicles.Where(x=>x.AutoId==personal).Delete();db.Orgvehicles.Where(x=>x.Organization==org||x.Organization==otherOrg).Delete();db.Orgranks.Where(x=>x.Uuid==actor).Delete();db.Organizations.Where(x=>x.Organization==org||x.Organization==otherOrg).Delete();db.Accounts.Where(x=>x.Login==tag).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
