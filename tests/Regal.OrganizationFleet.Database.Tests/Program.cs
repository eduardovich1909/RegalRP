using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationFleetPurchaseStore.Capacity(0)==5&&OrganizationFleetPurchaseStore.Capacity(1)==10&&OrganizationFleetPurchaseStore.Capacity(2)==15&&OrganizationFleetPurchaseStore.Capacity(3)==0,"exact family garage capacity");
Check(OrganizationFleetPurchaseStore.TryDebit(1000,100,1,300,out int cash,out int rb)&&cash==700&&rb==100&&OrganizationFleetPurchaseStore.TryDebit(1000,100,3,80,out cash,out rb)&&cash==1000&&rb==20&&!OrganizationFleetPurchaseStore.TryDebit(1000,100,3,101,out _,out _)&&!OrganizationFleetPurchaseStore.TryDebit(1000,100,2,0,out _,out _),"cash vs RB and positive price");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;var date=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));string tag="OF"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",orgName=tag+" Family",ranks=OrgVehicleGovSaleStore.DefaultRanksJson(),number="OZ"+Random.Shared.Next(1000,9999)+"Z";
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor,Name=orgName,Status=1,IsOpen=1,Stock=1,OfficeUP=0,Date=date,Money=100,Mats=10,Drugs=20,MedKits=30,BlipID=17,Ranks=ranks,Departments="{}"});
var member=new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date};db.Insert(member);
var auth=new OrgVehicleGovSaleSnapshot{Uuid=actor,OrgId=org,OwnerUuid=actor,Login=login,ActorName=name,MemberRank=0,DepartmentId=0,DepartmentRank=0,Joined=date,Access="[]",Lock="[]",Ranks=ranks,Departments="{}",OrgStatus=true};
var q=new OrganizationFleetQuote{Auth=auth,Route=1,Price=300,Office=0,Number=number,Model="adder",Slot=0,Components="{\"PrimColor\":{\"Red\":0,\"Green\":0,\"Blue\":0}}",Cash=1000,Rb=100,Fleet=Array.Empty<OrganizationFleetAsset>()};
var op=Guid.NewGuid();string fault=tag+"_fail";
OrganizationFleetReceipt Buy()=>OrganizationFleetPurchaseStore.Buy(db,q,op,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&!db.Orgvehicles.Any(x=>x.Organization==org)&&!db.GetTable<OrganizationFleetReceipt>().Any(x=>x.Actor==actor);
try{
Check(OrganizationFleetPurchaseStore.Valid(q)&&Clean(),"exact fixture");
var full=Enumerable.Range(0,5).Select(i=>new OrganizationFleetAsset{Number="OO"+(1000+i)+"X",Model="adder",Slot=i,Rank=0}).ToArray();
Check(OrganizationFleetPurchaseStore.FirstSlot(full,0)==-1&&OrganizationFleetPurchaseStore.FirstSlot(full,1)==5,"exact capacity and first available slot");
full[1].Number=full[0].Number.ToLowerInvariant();Check(!OrganizationFleetPurchaseStore.ValidFleet(full,1),"canonical duplicate fleet denied");
auth.OwnerUuid=actor+1;db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor+1).Update();
Check(Buy()==null&&Clean(),"non-owner lacking purchase grant");
auth.Access="["+((int)NeptuneEvo.Table.Models.RankToAccess.OrgBuyCars)+"]";
db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Access,auth.Access).Update();
Check(OrganizationFleetPurchaseStore.Valid(q),"personal organization grant permits purchase");
db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Access,"[]").Update();Check(Buy()==null&&Clean(),"persisted grant revoked before purchase");
auth.OwnerUuid=actor;auth.Access="[]";db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor).Update();
q.Cash--;Check(Buy()==null&&Clean(),"stale cash");q.Cash++;
q.Rb--;Check(Buy()==null&&Clean(),"stale RB");q.Rb++;
db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor+1).Update();Check(Buy()==null&&Clean(),"stale owner");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor).Update();
db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,1).Update();Check(Buy()==null&&Clean(),"stale membership");db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,0).Update();
db.Insert(new Orgvehicles{Organization=org,Number=number,Model="adder",Position=1,Rank=0,Components="{}",Petrol=100,Dirt=0});Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==1000,"stale fleet and alias");db.Orgvehicles.Where(x=>x.Organization==org).Delete();
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_fleet_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"atomic insert rollback");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationFleetPurchaseStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now);})).ToArray();start.Set();var outcomes=await Task.WhenAll(tasks);
Check(outcomes.Count(x=>x!=null)==1,"concurrent purchase once");var r=outcomes.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==700&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Orgvehicles.Single(x=>x.Organization==org).Number==number&&OrganizationFleetPurchaseStore.HasPending(db,actor,org),"exact cash and asset");
Check(Buy()==null,"replay denied");
Check(OrganizationDissolutionStore.PendingOther(db,actor,org),"pending fleet receipt blocks dissolution");
Check(PurchaseStore.PlateUsedByFleet(db,number)&&!PurchaseStore.LockIdentifier(db,272,number),"orthogonal plate item cannot alias newly acquired fleet vehicle");r.Price++;Check(!OrganizationFleetPurchaseStore.MarkPublished(db,r),"tampered receipt");r.Price--;
Check(OrganizationFleetPurchaseStore.Reconcile(db,r)&&!OrganizationFleetPurchaseStore.Reconcile(db,r),"startup proof once");
q.Fleet=OrganizationFleetPurchaseStore.ReadFleet(db,org);q.Number=number[..6]+"Y";q.Slot=1;q.Route=3;q.Price=80;q.Cash=700;op=Guid.NewGuid();r=Buy();
Check(r!=null&&db.Characters.Single(x=>x.Uuid==actor).Money==700&&db.Accounts.Single(x=>x.Login==login).Redbucks==20&&db.Orgvehicles.Count(x=>x.Organization==org)==2,"premium exact RB debit and distinct slot");
db.Orgvehicles.Where(x=>x.Organization==org&&x.Number==q.Number).Set(x=>x.Rank,1).Update();Check(!OrganizationFleetPurchaseStore.Reconcile(db,r),"startup stale asset denied");db.Orgvehicles.Where(x=>x.Organization==org&&x.Number==q.Number).Set(x=>x.Rank,0).Update();Check(OrganizationFleetPurchaseStore.Reconcile(db,r),"startup exact premium");
q.Fleet=OrganizationFleetPurchaseStore.ReadFleet(db,org);q.Number=number[..6]+"W";q.Slot=2;q.Route=2;q.Price=150;q.Cash=700;q.Rb=20;op=Guid.NewGuid();r=Buy();
Check(r!=null&&db.Characters.Single(x=>x.Uuid==actor).Money==550&&db.Accounts.Single(x=>x.Login==login).Redbucks==20&&OrganizationFleetPurchaseStore.Reconcile(db,r),"state showroom exact cash base payment");
Console.WriteLine($"{checks} organization fleet acquisition checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationFleetReceipt>().Where(x=>x.Actor==actor).Delete();db.Orgvehicles.Where(x=>x.Organization==org).Delete();db.Orgranks.Where(x=>x.Id==org).Delete();db.Organizations.Where(x=>x.Organization==org).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
