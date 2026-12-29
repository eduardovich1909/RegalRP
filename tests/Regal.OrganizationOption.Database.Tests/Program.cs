using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
var flags=OrganizationOptionStore.Keys.ToDictionary(k=>k,k=>false);flags["Armor"]=true;
Check(OrganizationOptionStore.TryMask(flags,out int mask)&&mask==(1<<OrganizationOptionStore.Index("Armor"))&&OrganizationOptionStore.Index("invalid")==-1,"exact virtual flag allowlist");
flags["invalid"]=true;Check(!OrganizationOptionStore.TryMask(flags,out _),"unknown flag rejected");
Check(OrganizationOptionStore.TryDebit(1000,100,1,40,out int cash,out int rb)&&cash==1000&&rb==60&&OrganizationOptionStore.TryDebit(1000,100,2,300,out cash,out rb)&&cash==700&&rb==100&&!OrganizationOptionStore.TryDebit(1000,100,1,101,out _,out _),"exact type RB and virtual flag cash");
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
var q=new OrganizationOptionQuote{Auth=auth,OrgName=orgName,Action=1,Price=40,Office=0,Stock=false,Open=false,Crime=false,Mask=0,Index=-1,Cash=1000,Rb=100};
var op=Guid.NewGuid();string fault=tag+"_fail";
OrganizationOptionReceipt Buy()=>OrganizationOptionStore.Buy(db,q,op,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Organizations.Single(x=>x.Organization==org).CrimeOptions==0&&!db.GetTable<OrganizationOptionReceipt>().Any(x=>x.Actor==actor);
try{
Check(OrganizationOptionStore.Valid(q)&&Clean(),"exact owner type-change fixture");
var intents=new OrganizationOptionIntentStore();var p=new object();var a=new object();var c=new object();var session=new object();var member=new object();var family=new object();
var intent=intents.Issue(q,"updtype",p,a,c,session,member,family,now);
Check(intent!=null&&intent.Matches(q,p,a,c,session,member,family,now)&&!intent.Matches(q,p,a,c,new object(),member,family,now),"typed exact original menu and session");
q.Price++;Check(!intent.Matches(q,p,a,c,session,member,family,now),"stale option configured price");q.Price--;
Check(intents.Take(actor,"invalid",intent.Token,p,a,c,session,now)==null&&intents.Take(actor,"updtype",intent.Token,p,a,c,session,now)==intent&&intents.Take(actor,"updtype",intent.Token,p,a,c,session,now)==null,"action-specific one-use option token");
var pending=new OrganizationUpgradeReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+1,Login=login+"pending",Name=name+"_other",OrgId=org,OrgName=orgName,Owner=actor,Joined=date,Action=2,Price=0,OfficeBefore=0,OfficeAfter=1,Created=now};
db.Insert(pending);try{Check(Buy()==null&&Clean()&&!OrganizationOptionStore.AdminSet(db,org,actor,orgName,false,true,0),"pending same-org paid office denies options/admin");}finally{db.GetTable<OrganizationUpgradeReceipt>().Where(x=>x.Operation==pending.Operation).Delete();}
var refund=new OrganizationDissolutionReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+1,Login=login+"pending",Name=name+"_other",OrgId=org,OrgName=orgName,Founded=date,MembersJson="[]",Created=now};
db.Insert(refund);try{Check(Buy()==null&&Clean(),"pending same-org refund denies options");}finally{db.GetTable<OrganizationDissolutionReceipt>().Where(x=>x.Operation==refund.Operation).Delete();}
q.Action=2;q.Index=OrganizationOptionStore.Index("Armor");q.Price=300;Check(Buy()==null&&Clean(),"disabled game type denies virtual flag purchase");q.Action=1;q.Index=-1;q.Price=40;
q.Rb--;Check(Buy()==null&&Clean(),"stale RB");q.Rb++;
db.Organizations.Where(x=>x.Organization==org).Set(x=>x.PistolScheme,(sbyte?)1).Update();Check(Buy()==null&&Clean(),"stale unrelated flag denies toggling");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.PistolScheme,(sbyte?)0).Update();
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_option_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back type and RB");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationOptionStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
Check(results.Count(x=>x!=null)==1,"concurrent type toggle only once");var r=results.Single(x=>x!=null);
Check(db.Organizations.Single(x=>x.Organization==org).CrimeOptions==1&&db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Accounts.Single(x=>x.Login==login).Redbucks==60,"exact RB type toggle");
Check(OrganizationDissolutionStore.PendingOther(db,actor,org)&&!OrganizationOptionStore.AdminSet(db,org,actor,orgName,true,false,0),"pending paid options block dissolution/admin same-flag writer");
Check(OrganizationOptionStore.Reconcile(db,r),"exact startup type ACK");
q.Crime=true;q.Action=2;q.Index=OrganizationOptionStore.Index("Armor");q.Price=300;q.Rb=60;op=Guid.NewGuid();
// Only type changes require actual owner, ordinary virtual flag purchase
// still respects a legitimate delegated permission and rechecks revocation.
auth.OwnerUuid=actor+1;db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor+1).Update();
auth.Access="["+((int)RankToAccess.OrgUpgrate)+"]";db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Access,auth.Access).Update();
Check(OrganizationOptionStore.Valid(q),"nonowner explicit upgrade grant authorizes virtual flag");
db.Orgranks.Where(x=>x.Uuid==actor).Set(x=>x.Access,"[]").Update();Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==1000,"persisted delegated grant revoked before purchase");
auth.OwnerUuid=actor;auth.Access="[]";db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor).Update();
r=Buy();Check(r!=null&&db.Organizations.Single(x=>x.Organization==org).ArmorScheme==1&&db.Characters.Single(x=>x.Uuid==actor).Money==700&&db.Accounts.Single(x=>x.Login==login).Redbucks==60,"exact virtual recipe flag and cash");
db.Organizations.Where(x=>x.Organization==org).Set(x=>x.PistolScheme,(sbyte?)1).Update();Check(!OrganizationOptionStore.Reconcile(db,r),"startup unrelated flag divergence denies ACK");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.PistolScheme,(sbyte?)0).Update();Check(OrganizationOptionStore.Reconcile(db,r),"exact recipe recovery");
q.Mask=r.MaskAfter;q.Cash=700;q.Action=2;op=Guid.NewGuid();Check(Buy()==null,"already purchased flag not paid twice");
q.Action=1;q.Index=-1;q.Price=40;op=Guid.NewGuid();r=Buy();Check(r!=null&&db.Organizations.Single(x=>x.Organization==org).CrimeOptions==0&&db.Organizations.Single(x=>x.Organization==org).ArmorScheme==1&&db.Accounts.Single(x=>x.Login==login).Redbucks==20&&OrganizationOptionStore.Reconcile(db,r),"disable type preserves purchased flags");
Check(OrganizationOptionStore.AdminSet(db,org,actor,orgName,false,true,q.Mask)&&db.Organizations.Single(x=>x.Organization==org).CrimeOptions==1&&db.Accounts.Single(x=>x.Login==login).Redbucks==20,"existing admin exact free type change no debit");
Check(!OrganizationOptionStore.AdminSet(db,org,actor,orgName,false,true,q.Mask),"stale admin CAS rejected");
q.Rb=20;q.Price=20;q.Crime=true;q.Action=1;q.Index=-1;
var scheme=OrganizationOptionStore.Copy(q);scheme.Action=2;scheme.Index=0;scheme.Price=10;
using var race=new ManualResetEventSlim();
var typeTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");race.Wait();return OrganizationOptionStore.Buy(conn,q,Guid.NewGuid(),now);});
var schemeTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");race.Wait();return OrganizationOptionStore.Buy(conn,scheme,Guid.NewGuid(),now);});
race.Set();await Task.WhenAll(typeTask,schemeTask);Check((typeTask.Result!=null)^(schemeTask.Result!=null),"concurrent type toggle vs virtual flag exactly one");
Console.WriteLine($"{checks} organization option checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationOptionReceipt>().Where(x=>x.Actor==actor).Delete();db.Orgranks.Where(x=>x.Id==org).Delete();db.Organizations.Where(x=>x.Organization==org).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
