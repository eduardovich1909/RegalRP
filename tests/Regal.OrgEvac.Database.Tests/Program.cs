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
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Org','Seller',100,'','[]',0)");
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
var q=new OrgEvacQuote{Auth=s,Fuel=40,Capacity=100,Dirt=3.5f,Health=350,SourceX=1,SourceY=2,SourceZ=3,SourceDimension=0,TargetX=10,TargetY=20,TargetZ=30,Heading=90,TargetDimension=500000+org};
Check(OrgEvacStore.Valid(q)&&!OrgVehicleGovSaleStore.CanSell(s),"rank threshold and exact vehicle identity without extra permission");
q.Auth.MemberRank=1;Check(!OrgEvacStore.Valid(q),"rank below fleet denied");q.Auth.MemberRank=2;
q.Dirt=float.NaN;Check(!OrgEvacStore.Valid(q),"nonfinite dirt rejected");q.Dirt=3.5f;
var op=Guid.NewGuid();OrgEvacReceipt Buy(int cash=100)=>OrgEvacStore.Buy(db,q,op,cash,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==100&&db.Orgvehicles.Single(x=>x.Organization==org).Petrol==100&&db.Orgvehicles.Single(x=>x.Organization==org).Dirt==0;
try{
 Check(Buy(19)==null&&Buy(99)==null&&Clean(),"insufficient or stale wallet");
 db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,(sbyte)1).Update();Check(Buy()==null&&Clean(),"persisted rank downgrade before debit");db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,(sbyte)2).Update();
 q.Auth.Slot=1;Check(Buy()==null&&Clean(),"stale garage slot");q.Auth.Slot=0;
 q.Auth.OrgId=otherOrg;Check(Buy()==null&&Clean(),"wrong family rejected");q.Auth.OrgId=org;
 db.Insert(new Orgvehicles{Organization=otherOrg,Number=number,Model="adder",Position=1,Rank=2,Components="{}",Dirt=0,Petrol=100});try{Check(Buy()==null&&Clean(),"ambiguous plate alias denied");}finally{db.Orgvehicles.Where(x=>x.Organization==otherOrg&&x.Number==number).Delete();}
 string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON org_evac_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
 try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back charge and fuel/dirt");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
 var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return OrgEvacStore.Buy(conn,q,op,100,now);})));
 Check(race.Count(x=>x!=null)==1,"concurrent exact evacuation once");var r=race.Single(x=>x!=null);
 Check(r.CashAfter==80&&r.DbFuelBefore==100&&r.Fuel==40&&r.DbDirtBefore==0&&r.Dirt==3.5f&&db.Orgvehicles.Single(x=>x.Organization==org).Petrol==40&&db.Orgvehicles.Single(x=>x.Organization==org).Dirt==3.5f,"exact 20 cash and actual live fuel/dirt persisted");
 Check(OrgEvacStore.HasPending(db,actor,number)&&Buy()==null,"pending and replay denied");
 db.Orgvehicles.Where(x=>x.Organization==org).Set(x=>x.Petrol,41).Update();Check(!OrgEvacStore.Reconcile(db,r),"divergent persisted fuel denies recovery");db.Orgvehicles.Where(x=>x.Organization==org).Set(x=>x.Petrol,40).Update();
 Check(OrgEvacStore.Reconcile(db,r)&&!OrgEvacStore.Reconcile(db,r),"exact no-replay recovery");
 Console.WriteLine($"{checks} organization evacuation checks passed.");
}finally{db.GetTable<OrgEvacReceipt>().Where(x=>x.Actor==actor).Delete();db.Orgvehicles.Where(x=>x.Organization==org||x.Organization==otherOrg).Delete();db.Orgranks.Where(x=>x.Uuid==actor).Delete();db.Organizations.Where(x=>x.Organization==org||x.Organization==otherOrg).Delete();db.Accounts.Where(x=>x.Login==tag).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
