using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationUpgradeStore.TryDebit(1000,100,1,300,out int cash,out int rb)&&cash==700&&rb==100&&OrganizationUpgradeStore.TryDebit(1000,100,3,80,out cash,out rb)&&cash==1000&&rb==20&&OrganizationUpgradeStore.TryDebit(0,0,2,0,out _,out _)&&!OrganizationUpgradeStore.TryDebit(1000,100,3,101,out _,out _),"cash/RB original amounts and explicit configured zero");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;var date=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));string tag="OU"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",otherName=tag+"_Other",orgName=tag+" Family",ranks=OrgVehicleGovSaleStore.DefaultRanksJson();
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'Other',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int other=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=other,Character3=-1,Characters=$"[{actor},{other},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor,Name=orgName,Status=1,IsOpen=0,Stock=0,OfficeUP=0,Date=date,Money=100,Mats=10,Drugs=20,MedKits=30,BlipID=17,Ranks=ranks,Departments="{}"});
int org2=db.InsertWithInt32Identity(new Organizations{OwnerUUID=other,Name=orgName+"2",Status=1,IsOpen=0,Stock=0,OfficeUP=0,Date=date,Money=100,Mats=10,Drugs=20,MedKits=30,BlipID=17,Ranks=ranks,Departments="{}"});
db.Insert(new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});db.Insert(new Orgranks{Uuid=other,Name=otherName,Id=org2,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});
OrgVehicleGovSaleSnapshot Auth(int id,string n,int organization)=>new OrgVehicleGovSaleSnapshot{Uuid=id,OrgId=organization,OwnerUuid=id,Login=login,ActorName=n,MemberRank=0,DepartmentId=0,DepartmentRank=0,Joined=date,Access="[]",Lock="[]",Ranks=ranks,Departments="{}",OrgStatus=true};
var auth=Auth(actor,name,org);
var q=new OrganizationUpgradeQuote{Auth=auth,OrgName=orgName,Action=1,Price=300,Office=0,Stock=false,Open=false,Cash=1000,Rb=100};
var op=Guid.NewGuid();string fault=tag+"_fail";
OrganizationUpgradeReceipt Buy()=>OrganizationUpgradeStore.Buy(db,q,op,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Organizations.Single(x=>x.Organization==org).Stock==0&&db.Organizations.Single(x=>x.Organization==org).OfficeUP==0&&!db.GetTable<OrganizationUpgradeReceipt>().Any(x=>x.Actor==actor);
try{
Check(OrganizationUpgradeStore.Valid(q)&&Clean(),"exact original stock fixture");
// Actual immutable queue implementation: newer wallet/RB entries cannot be
// acknowledged by older writes; the no-pending gate must wait for both.
var walletQueue=new LatestWrites<int,int>();var rbQueue=new LatestWrites<string,int>();
walletQueue.Put(actor,900);rbQueue.Put(login,90);walletQueue.TryPeek(actor,out var oldWallet);rbQueue.TryPeek(login,out var oldRb);
walletQueue.Put(actor,1000);rbQueue.Put(login,100);
Check(!walletQueue.Acknowledge(oldWallet)&&!rbQueue.Acknowledge(oldRb)&&walletQueue.TryPeek(actor,out _)&&rbQueue.TryPeek(login,out _),"stale wallet/RB acknowledgement leaves both newer queues pending");
walletQueue.TryPeek(actor,out var exactWallet);rbQueue.TryPeek(login,out var exactRb);
Check(walletQueue.Acknowledge(exactWallet)&&!walletQueue.TryPeek(actor,out _)&&rbQueue.TryPeek(login,out _),"draining only wallet still leaves account RB pending");
Check(rbQueue.Acknowledge(exactRb)&&!rbQueue.TryPeek(login,out _),"exact wallet and account queues both drained");
var pendingRefund=new OrganizationDissolutionReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=other,Login=login,Name=otherName,OrgId=org,OrgName=orgName,Founded=date,MembersJson="[]",Created=now};
db.Insert(pendingRefund);try{Check(Buy()==null&&Clean(),"pending refund in same organization denies warehouse purchase");}finally{db.GetTable<OrganizationDissolutionReceipt>().Where(x=>x.Operation==pendingRefund.Operation).Delete();}
var pendingFleet=new OrganizationFleetReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=other,Login=login,Name=otherName,OrgId=org,Owner=actor,Route=1,Price=1,Office=0,Number="OP1234Q",Model="adder",Slot=0,Components="{}",CashBefore=1,CashAfter=0,Created=now};
db.Insert(pendingFleet);try{Check(Buy()==null&&Clean(),"pending fleet purchase in same organization denies warehouse");}finally{db.GetTable<OrganizationFleetReceipt>().Where(x=>x.Operation==pendingFleet.Operation).Delete();}
var p=new object();var a=new object();var c=new object();var s=new object();var m=new object();var o=new object();var intents=new OrganizationUpgradeIntentStore();
var intent=intents.Issue(q,p,a,c,s,m,o,now);Check(intent!=null&&intent.Matches(q,p,a,c,s,m,o,now)&&!intent.Matches(q,p,a,c,new object(),m,o,now),"exact immutable online menu/session");
q.Price++;Check(!intent.Matches(q,p,a,c,s,m,o,now),"stale configured price invalidates offer");q.Price--;
Check(intents.Take(actor,1,intent.Token,p,a,c,s,now)==intent&&intents.Take(actor,1,intent.Token,p,a,c,s,now)==null,"only one typed action consume");
q.Cash--;Check(Buy()==null&&Clean(),"stale cash denies");q.Cash++;
q.Rb--;Check(Buy()==null&&Clean(),"stale exact RB denies");q.Rb++;
db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,1).Update();Check(Buy()==null&&Clean(),"persisted member role stale");db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,0).Update();
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_upgrade_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back paid flag, cash/RB");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationUpgradeStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
Check(results.Count(x=>x!=null)==1,"concurrent warehouse purchase once");var r=results.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==700&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Organizations.Single(x=>x.Organization==org).Stock==1&&db.Organizations.Single(x=>x.Organization==org).Money==100&&db.Organizations.Single(x=>x.Organization==org).Mats==10,"stock flag exact cash no unrelated resource change");
var second=new OrganizationUpgradeQuote{Auth=Auth(other,otherName,org2),OrgName=orgName+"2",Action=1,Price=300,Office=0,Stock=false,Open=false,Cash=1000,Rb=100};
Check(OrganizationUpgradeStore.Buy(db,second,Guid.NewGuid(),now)==null&&db.Characters.Single(x=>x.Uuid==other).Money==1000,"pending same-account other character blocked");
Check(OrganizationDissolutionStore.PendingOther(db,actor,org),"pending paid upgrade blocks dissolution/refund");
Check(OrganizationUpgradeStore.Reconcile(db,r)&&!OrganizationUpgradeStore.Reconcile(db,r),"exact startup stock proof without replay");
q.Stock=true;q.Cash=700;q.Action=2;q.Price=200;op=Guid.NewGuid();r=Buy();
Check(r!=null&&db.Characters.Single(x=>x.Uuid==actor).Money==500&&db.Organizations.Single(x=>x.Organization==org).OfficeUP==1&&OrganizationUpgradeStore.Reconcile(db,r),"office first cash exact grade");
q.Office=1;q.Cash=500;q.Action=3;q.Price=80;op=Guid.NewGuid();r=Buy();
Check(r!=null&&db.Characters.Single(x=>x.Uuid==actor).Money==500&&db.Accounts.Single(x=>x.Login==login).Redbucks==20&&db.Organizations.Single(x=>x.Organization==org).OfficeUP==2,"office second exact RB debit");
db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OfficeUP,(sbyte?)1).Update();Check(!OrganizationUpgradeStore.Reconcile(db,r),"startup divergent grade denied");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OfficeUP,(sbyte?)2).Update();Check(OrganizationUpgradeStore.Reconcile(db,r),"exact final office ACK");
q.Office=2;q.Rb=20;op=Guid.NewGuid();Check(Buy()==null,"no further grant at maximum grade");
// Actual competing upgrade and dissolution, same actor/account and exact org row.
second.Rb=20;second.Price=100;
var dissolution=new OrganizationDissolutionSnapshot{Quote=new OrganizationDissolutionQuote{Actor=other,OrgId=org2,Login=login,Name=otherName,OrgName=orgName+"2",OfficeUpgrade=0,Stock=false,Open=false,CreatePrice=300,OfficePrice=0,StockPrice=0,Refund=150,OwnerRank=0,Founded=date,Joined=date},Cash=1000,MoneyBaseline=100,MoneyRetained=100,ResourceBaseline=new FractionResourceSnapshot(10,20,30),ResourceRetained=new FractionResourceSnapshot(10,20,30),BlipId=17,Members=OrganizationDissolutionStore.ReadMembers(db,org2)};
using var race=new ManualResetEventSlim();
var upgradeTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");race.Wait();return OrganizationUpgradeStore.Buy(conn,second,Guid.NewGuid(),now);});
var refundTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");race.Wait();return OrganizationDissolutionStore.Dissolve(conn,dissolution,Guid.NewGuid(),now);});
race.Set();await Task.WhenAll(upgradeTask,refundTask);
Check((upgradeTask.Result!=null)^(refundTask.Result!=null),"actual concurrent upgrade vs dissolution/refund settles exactly one");
var otherCash=db.Characters.Single(x=>x.Uuid==other).Money;var otherOrg=db.Organizations.Single(x=>x.Organization==org2);
Check(upgradeTask.Result!=null?otherCash==900&&otherOrg.Status==1&&otherOrg.Stock==1:otherCash==1150&&otherOrg.Status==0,"competing refund/upgrade conserves each exact outcome");
Console.WriteLine($"{checks} organization upgrade checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationUpgradeReceipt>().Where(x=>x.Actor==actor||x.Actor==other).Delete();db.GetTable<OrganizationDissolutionReceipt>().Where(x=>x.Actor==other).Delete();db.Orgranks.Where(x=>x.Id==org||x.Id==org2).Delete();db.Organizations.Where(x=>x.Organization==org||x.Organization==org2).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor||x.Uuid==other).Delete();}
