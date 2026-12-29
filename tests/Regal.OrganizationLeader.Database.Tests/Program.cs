using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;var date=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));string tag="OO"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",orgName=tag+" Family",ranks=OrgVehicleGovSaleStore.DefaultRanksJson();
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-1,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor,Name=orgName,Status=1,IsOpen=0,Stock=0,OfficeUP=0,Date=date,Money=100,Mats=10,Drugs=20,MedKits=30,BlipID=17,Ranks=ranks,Departments="{}",CrimeOptions=0,PistolScheme=0,PistolMk2Scheme=0,Pistol50Scheme=0,HeavyPistolScheme=0,PumpShotgunScheme=0,DoubleBarrelShotgunScheme=0,SawnOffShotgunScheme=0,MiniSMGScheme=0,SMGMk2Scheme=0,MachinePistolScheme=0,MicroSMGScheme=0,CombatPDWScheme=0,CompactRifleScheme=0,AssaultRifleScheme=0,ArmorScheme=0});
db.Insert(new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});
var auth=new OrgVehicleGovSaleSnapshot{Uuid=actor,OrgId=org,OwnerUuid=actor,Login=login,ActorName=name,MemberRank=0,DepartmentId=0,DepartmentRank=0,Joined=date,Access="[]",Lock="[]",Ranks=ranks,Departments="{}",OrgStatus=true};

db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'Target',500,'','[]',0,0,0)",new DataParameter("first",tag));
int target=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Accounts.Where(x=>x.Login==login).Set(x=>x.Character2,target).Set(x=>x.Characters,$"[{actor},{target},-2,-2,-2,-2]").Update();
db.Insert(new Orgranks{Uuid=target,Name=tag+"_Target",Id=org,Rank=1,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});
var t=new OrgVehicleGovSaleSnapshot{Uuid=target,OrgId=org,OwnerUuid=actor,Login=login,ActorName=tag+"_Target",MemberRank=1,DepartmentId=0,DepartmentRank=0,Joined=date,Access="[]",Lock="[]",Ranks=ranks,Departments="{}",OrgStatus=true};
var q=new OrganizationLeaderQuote{Actor=auth,Target=t,OrgName=orgName,Price=40,Cash=1000,Rb=100};
string secondLogin=login+"target";
var op=Guid.NewGuid();
OrganizationLeaderReceipt Buy()=>OrganizationLeaderStore.Buy(db,q,op,now);
bool Clean()=>db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Organizations.Single(x=>x.Organization==org).OwnerUUID==actor&&db.Orgranks.Single(x=>x.Uuid==actor).Rank==0&&db.Orgranks.Single(x=>x.Uuid==target).Rank==1;
try{
Check(OrganizationLeaderStore.Valid(q),"same account distinct member valid");
t.Uuid=actor;Check(Buy()==null&&Clean(),"self rejected before debit");t.Uuid=target;
t.MemberRank=2;Check(Buy()==null&&Clean(),"stale target rank");t.MemberRank=1;
t.Joined=date.AddSeconds(1);Check(Buy()==null&&Clean(),"stale target join date");t.Joined=date;
q.Rb--;Check(Buy()==null&&Clean(),"stale RB");q.Rb++;
q.Price=101;Check(Buy()==null&&Clean(),"insufficient RB");q.Price=40;
t.Login=login+"missing";Check(Buy()==null&&Clean(),"missing target account");t.Login=login;
db.Orgranks.Where(x=>x.Uuid==target).Set(x=>x.Access,"[1]").Update();Check(Buy()==null&&Clean(),"stale target access");db.Orgranks.Where(x=>x.Uuid==target).Set(x=>x.Access,"[]").Update();
db.Insert(new Orgranks{Uuid=target,Name=tag+"_Target",Id=org,Rank=1,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});
Check(Buy()==null,"duplicate ambiguous member rejected");db.Orgranks.Where(x=>x.Uuid==target).Delete();db.Insert(new Orgranks{Uuid=target,Name=tag+"_Target",Id=org,Rank=1,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date});
var pending=new OrganizationUpgradeReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+1,Login=login+"pending",Name=name+"_other",OrgId=org,OrgName=orgName,Owner=actor,Joined=date,Action=2,Price=0,OfficeBefore=0,OfficeAfter=1,Created=now};
db.Insert(pending);try{Check(Buy()==null&&Clean(),"pending upgrade denies transfer");}finally{db.GetTable<OrganizationUpgradeReceipt>().Where(x=>x.Operation==pending.Operation).Delete();}

string fault=tag+"_fail";
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_leader_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"atomic rollback");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationLeaderStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
Check(results.Count(x=>x!=null)==1,"concurrent leader transfer only once");var r=results.Single(x=>x!=null);
Check(db.Accounts.Single(x=>x.Login==login).Redbucks==60&&db.Organizations.Single(x=>x.Organization==org).OwnerUUID==target&&db.Orgranks.Single(x=>x.Uuid==actor).Rank==1&&db.Orgranks.Single(x=>x.Uuid==target).Rank==0,"exact owner and rank swap");
Check(Buy()==null&&OrganizationDissolutionStore.PendingOther(db,target,org),"replay and dissolution blocked before ACK");
db.Orgranks.Where(x=>x.Uuid==target).Set(x=>x.Rank,(sbyte)2).Update();Check(!OrganizationLeaderStore.Reconcile(db,r),"divergent rank denies recovery");db.Orgranks.Where(x=>x.Uuid==target).Set(x=>x.Rank,(sbyte)0).Update();
Check(OrganizationLeaderStore.Reconcile(db,r)&&!OrganizationLeaderStore.Reconcile(db,r),"exact one-use recovery");
db.Accounts.Where(x=>x.Login==login).Set(x=>x.Character2,-1).Set(x=>x.Characters,$"[{actor},-2,-2,-2,-2,-2]").Update();
db.Insert(new Accounts{Login=secondLogin,Email=secondLogin+"@example.invalid",Password="test",Hwid=tag+"target",Ip="127.0.0.1",Socialclub=tag+"target",Redbucks=77,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=target,Character2=-1,Character3=-1,Characters=$"[{target},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
t.Login=secondLogin;t.MemberRank=0;t.OwnerUuid=target;auth.OwnerUuid=target;auth.MemberRank=1;
var reverse=new OrganizationLeaderQuote{Actor=t,Target=auth,OrgName=orgName,Price=0,Cash=500,Rb=77};
var restored=OrganizationLeaderStore.Buy(db,reverse,Guid.NewGuid(),now);
Check(restored!=null&&db.Accounts.Single(x=>x.Login==login).Redbucks==60&&db.Accounts.Single(x=>x.Login==secondLogin).Redbucks==77&&db.Organizations.Single(x=>x.Organization==org).OwnerUUID==actor&&OrganizationLeaderStore.Reconcile(db,restored),"distinct persisted accounts, offline member, explicit zero price and exact reverse ranks");
Console.WriteLine($"{checks} organization leader checks passed.");
}finally{db.GetTable<OrganizationLeaderReceipt>().Where(x=>x.OrgId==org).Delete();db.Orgranks.Where(x=>x.Id==org).Delete();db.Organizations.Where(x=>x.Organization==org).Delete();db.Accounts.Where(x=>x.Login==login||x.Login==secondLogin).Delete();db.Characters.Where(x=>x.Uuid==actor||x.Uuid==target).Delete();}
