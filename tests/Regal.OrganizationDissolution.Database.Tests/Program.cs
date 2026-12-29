using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationDissolutionStore.TryRefund(301,401,501,0,false,out int refund)&&refund==150&&OrganizationDissolutionStore.TryRefund(301,401,501,2,true,out refund)&&refund==600,"original integer half tariff for base/actual upgrades");
Check(!OrganizationDissolutionStore.TryRefund(-1,401,501,2,true,out _)&&!OrganizationDissolutionStore.TryRefund(int.MaxValue,int.MaxValue,int.MaxValue,2,true,out _),"negative tariff and overflow rejected");
Check(OrganizationDissolutionStore.TryBalance(100,20,50,out int cash,out ulong earned)&&cash==150&&earned==70&&!OrganizationDissolutionStore.TryBalance(int.MaxValue,0,1,out _,out _),"exact wallet and earned credit checked");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;var date=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));string tag="OD"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",orgName=tag+" Family",ranks=OrgVehicleGovSaleStore.DefaultRanksJson();
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,100,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor,Name=orgName,Status=1,IsOpen=1,Stock=1,OfficeUP=1,Date=date,Money=100,Mats=10,Drugs=20,MedKits=30,BlipID=17,Ranks=ranks,Departments="{}"});int other=actor+1_000_000;
var ownerMember=new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date};
var otherMember=new Orgranks{Uuid=other,Name=tag+"_Other",Id=org,Rank=1,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=date};db.Insert(ownerMember);db.Insert(otherMember);
int weapon=db.InsertWithInt32Identity(new ItemsData{DataId="Organization_"+org,Location="Organization",SlotId=0,ItemId=1,ItemCount=3,ItemData=""});
var q=new OrganizationDissolutionQuote{Actor=actor,OrgId=org,Login=login,Name=name,OrgName=orgName,OfficeUpgrade=1,Stock=true,Open=true,CreatePrice=301,OfficePrice=401,StockPrice=501,Refund=600,OwnerRank=0,Founded=date,Joined=date};
var scope=new OrganizationDissolutionSnapshot{Quote=q,Cash=1000,Earned=100,MoneyBaseline=100,MoneyRetained=120,ResourceBaseline=new FractionResourceSnapshot(10,20,30),ResourceRetained=new FractionResourceSnapshot(11,20,30),BlipId=17,Members=OrganizationDissolutionStore.ReadMembers(db,org)};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";int newOrg=0;
bool Unchanged()=>db.Characters.Single(c=>c.Uuid==actor).Money==1000&&db.Characters.Single(c=>c.Uuid==actor).Earnedmoney==100&&db.Organizations.Single(o=>o.Organization==org).Status==1&&
    db.Organizations.Single(o=>o.Organization==org).Money==100&&OrganizationResourceStore.Read(db,org)==scope.ResourceBaseline&&db.Orgranks.Count(m=>m.Id==org)==2&&!db.GetTable<OrganizationDissolutionReceipt>().Any(r=>r.Operation==token)&&db.ItemsData.Any(i=>i.AutoId==weapon&&i.ItemCount==3);
OrganizationDissolutionReceipt Dissolve()=>OrganizationDissolutionStore.Dissolve(db,scope,op,now);
try
{
    Check(OrganizationDissolutionStore.Valid(q)&&OrganizationDissolutionStore.ValidMembers(scope.Members,org,actor)&&Unchanged(),"exact current owner even rank0 and offline other member fixture");
    var p=new object();var a=new object();var c=new object();var s=new object();var m=new object();var o=new object();var intents=new OrganizationDissolutionIntentStore();
    var offer=intents.Issue(q,p,a,c,s,m,o,now);Check(offer!=null&&offer.Matches(q,p,a,c,s,m,o,now)&&!offer.Matches(q,p,a,c,s,m,new object(),now),"exact owner session/tablet asset bound");
    q.OfficeUpgrade=0;Check(!offer.Matches(q,p,a,c,s,m,o,now),"refund/upgrade change invalidates quote");q.OfficeUpgrade=1;
    Check(intents.Take(actor,offer.Token,p,a,c,new object(),now)==null&&intents.Take(actor,offer.Token,p,a,c,s,now)==offer&&intents.Take(actor,offer.Token,p,a,c,s,now)==null,"exact session and one-use refund token");
    offer=intents.Issue(q,p,a,c,s,m,o,now);Check(intents.Take(actor,offer.Token,p,a,c,s,now.AddMinutes(5))==null,"expired refund token rejected");
    q.Login+="x";Check(Dissolve()==null&&Unchanged(),"wrong account");q.Login=login;
    scope.Cash--;Check(Dissolve()==null&&Unchanged(),"stale wallet denied");scope.Cash++;
    db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,other).Update();Check(Dissolve()==null&&db.Characters.Single(c=>c.Uuid==actor).Money==1000,"stale persisted owner blocks refund");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,actor).Update();
    db.Orgranks.Where(x=>x.Uuid==other).Set(x=>x.Rank,2).Update();Check(Dissolve()==null&&Unchanged(),"stale exact offline member rank");db.Orgranks.Where(x=>x.Uuid==other).Set(x=>x.Rank,1).Update();
    db.Insert(otherMember);Check(Dissolve()==null&&db.Orgranks.Count(x=>x.Id==org)==3&&db.Characters.Single(c=>c.Uuid==actor).Money==1000,"duplicate legacy member denied without deleting rows");db.Orgranks.Where(x=>x.Uuid==other&&x.Id==org).Delete();db.Insert(otherMember);
    db.Insert(new Orgvehicles{Organization=org,Number=tag+"V",Model="adder",Position=0,Rank=0,Components="{}",Petrol=100,Dirt=0});
    Check(Dissolve()==null&&Unchanged(),"nonempty persisted fleet blocks dissolution");db.Orgvehicles.Where(v=>v.Organization==org).Delete();
    scope.MoneyBaseline--;Check(Dissolve()==null&&Unchanged(),"stale retained treasury baseline rejects");scope.MoneyBaseline++;
    scope.ResourceBaseline=new FractionResourceSnapshot(10,20,31);Check(Dissolve()==null&&db.Characters.Single(c=>c.Uuid==actor).Money==1000,"stale unrelated retained resource baseline rejects");scope.ResourceBaseline=new FractionResourceSnapshot(10,20,30);
    var pending=new OrganizationCashReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=other,OrgId=org,OwnerUuid=actor,Login=tag+"other",Name=tag+"_Other",OfficeUpgrade=1,Direction=2,Amount=1,StockEpoch=1,CashBefore=10,CashAfter=9,MoneyPersistedBefore=100,MoneyBefore=100,MoneyAfter=101,Created=now};db.Insert(pending);
    try{Check(Dissolve()==null&&Unchanged(),"another member's pending same-org cash transfer blocks dissolution");}finally{db.GetTable<OrganizationCashReceipt>().Where(r=>r.Operation==pending.Operation).Delete();}
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_dissolution_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test failure'");
    try{bool failed=false;try{Dissolve();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back all members, status, retained balances and wallet");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    using var start=new ManualResetEventSlim();var ops=new[]{op,Guid.NewGuid()};var tasks=ops.Select(key=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationDissolutionStore.Dissolve(conn,scope,key,now);})).ToArray();start.Set();var outcomes=await Task.WhenAll(tasks);
    Check(outcomes.Count(x=>x!=null)==1,"concurrent refund requests settle exactly once");var r=outcomes.Single(x=>x!=null);op=Guid.Parse(r.Operation);
    var inactive=db.Organizations.Single(x=>x.Organization==org);
    Check(inactive.Status==0&&inactive.BlipID==-1&&inactive.OwnerUUID==actor&&inactive.Name==orgName&&inactive.Money==120&&inactive.Mats==11&&inactive.Drugs==20&&inactive.MedKits==30&&inactive.IsOpen==1&&
        !db.Orgranks.Any(x=>x.Id==org)&&db.Characters.Single(c=>c.Uuid==actor).Money==1600&&db.Characters.Single(c=>c.Uuid==actor).Earnedmoney==700&&db.ItemsData.Any(i=>i.AutoId==weapon&&i.ItemCount==3),"atomic inactive status, exact members, original refund/earned and unchanged retained weapon/resources");
    Check(OrganizationDissolutionStore.ReceiptMembers(r)?.Length==2&&OrganizationDissolutionStore.HasPending(db,actor,org),"receipt exact member scope pending");
    var premature=new OrganizationCreationSnapshot{Quote=new OrganizationCreationQuote{Actor=actor,Login=login,Name=name,Price=300,AdminLevel=0,Warns=0,DimensionBase=500000},Cash=1600,OrganizationName=orgName,Ranks=ranks};
    Check(OrganizationCreationStore.Create(db,premature,Guid.NewGuid(),now)==null&&db.Characters.Single(c=>c.Uuid==actor).Money==1600,"owner cannot recreate family before pending dissolution publication");
    r.Refund++;Check(!OrganizationDissolutionStore.MarkPublished(db,r),"mismatched refund ACK denied");r.Refund--;
    db.Organizations.Where(x=>x.Organization==org).Set(x=>x.Money,121).Update();Check(!OrganizationDissolutionStore.Reconcile(db,r),"startup retained cash divergence denies ACK");db.Organizations.Where(x=>x.Organization==org).Set(x=>x.Money,120).Update();
    db.Insert(otherMember);Check(!OrganizationDissolutionStore.Reconcile(db,r),"startup resurrected member denies ACK");db.Orgranks.Where(x=>x.Uuid==other&&x.Id==org).Delete();
    Check(OrganizationDissolutionStore.Reconcile(db,r)&&!OrganizationDissolutionStore.Reconcile(db,r)&&!OrganizationDissolutionStore.HasPending(db,actor,org),"exact startup dissolution proof without duplicate credit");
    var create=new OrganizationCreationSnapshot{Quote=new OrganizationCreationQuote{Actor=actor,Login=login,Name=name,Price=300,AdminLevel=0,Warns=0,DimensionBase=500000},Cash=1600,OrganizationName=orgName,Ranks=ranks};
    var newReceipt=OrganizationCreationStore.Create(db,create,Guid.NewGuid(),now.AddSeconds(1));Check(newReceipt!=null&&newReceipt.OrgId!=org&&OrganizationCreationStore.MarkPublished(db,newReceipt),"inactive name/owner can legitimately create a new family");newOrg=newReceipt.OrgId;
    Check(db.Orgranks.Where(x=>x.Uuid==actor&&x.Id==org&&x.Date==date).Set(x=>x.Rank,0).Update()==0&&db.Orgranks.Single(x=>x.Uuid==actor).Id==newOrg&&db.Orgranks.Single(x=>x.Uuid==actor).Rank==2&&Dissolve()==null&&db.Characters.Single(c=>c.Uuid==actor).Money==1300,"old membership identity and old refund cannot mutate recreated family");
    Console.WriteLine($"{checks} organization dissolution checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationDissolutionReceipt>().Where(r=>r.Actor==actor).Delete();db.GetTable<OrganizationCreationReceipt>().Where(r=>r.Actor==actor).Delete();db.Orgranks.Where(m=>m.Id==org||newOrg>0&&m.Id==newOrg).Delete();db.Orgvehicles.Where(v=>v.Organization==org).Delete();db.Organizations.Where(o=>o.Organization==org||o.Organization==newOrg).Delete();db.ItemsData.Where(i=>i.AutoId==weapon).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
