using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationResourceStore.StockLimit(FractionResourceKind.Materials)==50000&&OrganizationResourceStore.StockLimit(FractionResourceKind.Drugs)==10000&&OrganizationResourceStore.StockLimit(FractionResourceKind.Medkits)==int.MaxValue,"actual family stock caps retained");
var a=new OrganizationCashSnapshot{Actor=100,OrgId=1,OwnerUuid=101,Rank=0,DepartmentId=0,DepartmentRank=0,OfficeUpgrade=0,Login="test",Name="Test_User",Access="[]",Lock="[]",Ranks=OrgVehicleGovSaleStore.DefaultRanksJson(),Departments="{}",Joined=DateTime.Now,StockEpoch=1,Open=true};
var q=new OrganizationResourceSnapshot{Authority=a,Kind=FractionResourceKind.Materials,Direction=StockMoneyDirection.Put,Stock=new FractionResourceSnapshot(100,30,5)};
ItemsData Row(int id,int slot,int n,short item=13,string location="inventory",string data="")=>new ItemsData{AutoId=id,DataId="char_"+a.Actor,Location=location,SlotId=(short)slot,ItemId=item,ItemData=data,ItemCount=n};
var source=new[]{Row(1,0,5),Row(2,1,10),Row(3,2,1,1),Row(4,0,5,13,"fastSlots")};
Check(OrganizationResourceStore.TryPlan(q,7,source,out var dep)&&dep.StockAfter.Materials==107&&dep.Changes.Count==2&&dep.InventoryBefore==15&&dep.InventoryAfter==8&&dep.Changes[0].After==null&&dep.Changes[1].After.ItemCount==8,"exact sorted deposit consumes inventory only");
Check(!OrganizationResourceStore.TryPlan(q,16,source,out _)&&!OrganizationResourceStore.TryPlan(q,0,source,out _)&&!OrganizationResourceStore.TryPlan(q,-1,source,out _),"no fast slot consumption or invalid amount");
q.Stock=new FractionResourceSnapshot(50000,30,5);Check(!OrganizationResourceStore.TryPlan(q,1,source,out _),"family actual 50k cap, not faction cap");q.Stock=new FractionResourceSnapshot(100,30,5);
q.Direction=StockMoneyDirection.Take;Check(OrganizationResourceStore.TryPlan(q,7,source,out var take)&&take.StockAfter.Materials==93&&take.Changes.Count==1&&take.Changes[0].After.ItemCount==12,"ordinary family rank can withdraw under existing rule");
Check(!OrganizationResourceStore.TryPlan(q,101,source,out _)&&!OrganizationResourceStore.TryPlan(q,1,new[]{Row(5,0,4000,13,"fastSlots")},out _)&&!OrganizationResourceStore.TryPlan(q,1,Enumerable.Range(0,100).Select(i=>Row(100+i,i,1,2)).ToArray(),out _),"insufficient stock, actual carry including fast slots and full inventory denied");
Check(!OrganizationResourceStore.TryPlan(q,1,new[]{Row(5,0,4000,13,"trade")},out _),"legacy family total mats limit includes stale trade rows but not backpack");
q.Direction=StockMoneyDirection.Put;Check(!OrganizationResourceStore.TryPlan(q,1,new[]{Row(1,0,5,13,"inventory","custom")},out _),"custom identity not silently consumed");
q.Kind=FractionResourceKind.Drugs;q.Stock=new FractionResourceSnapshot(100,10000,5);Check(!OrganizationResourceStore.TryPlan(q,1,new[]{Row(1,0,5,14)},out _),"actual drug cap");
q.Kind=FractionResourceKind.Medkits;q.Stock=new FractionResourceSnapshot(100,30,int.MaxValue);Check(!OrganizationResourceStore.TryPlan(q,1,new[]{Row(1,0,5,1)},out _),"medkit representable bound");
q.Direction=StockMoneyDirection.Take;Check(!OrganizationResourceStore.TryPlan(q,1,new[]{Row(1,0,10,1,"fastSlots")},out _),"actual medkit total carrying bound");
q.Kind=FractionResourceKind.Materials;q.Direction=StockMoneyDirection.Put;q.Stock=new FractionResourceSnapshot(100,30,5);
var p=new object();var account=new object();var character=new object();var session=new object();var member=new object();var orgObject=new object();var shape=new object();var issued=DateTime.UtcNow;
var intents=new OrganizationResourceIntentStore();var draft=intents.Issue(q,source,p,account,character,session,member,orgObject,shape,issued);
Check(draft!=null&&draft.Matches(q,source,p,account,character,session,member,orgObject,shape,issued),"exact family resource draft binds actual scope");
source[0].ItemCount++;Check(!draft.Matches(q,source,p,account,character,session,member,orgObject,shape,issued),"stale item count invalidates immutable draft");source[0].ItemCount--;
a.StockEpoch++;Check(!draft.Matches(q,source,p,account,character,session,member,orgObject,shape,issued),"exact close/reopen epoch");a.StockEpoch--;
a.Money=999;a.Cash=999;Check(draft.Matches(q,source,p,account,character,session,member,orgObject,shape,issued),"cash-only balance change does not invalidate resource menu");
Check(intents.Take(a.Actor,draft.Token,p,account,character,new object(),issued)==null&&intents.Take(a.Actor,draft.Token,p,account,character,session,issued)==draft&&intents.Take(a.Actor,draft.Token,p,account,character,session,issued)==null,"exact session one use");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="OR"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',1000,'','[]',0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+1,Status=1,IsOpen=1,OfficeUP=0,Money=100,Mats=100,Drugs=30,MedKits=5,Ranks="-1",Departments="{}"});
db.Insert(new Orgranks{Uuid=actor,Name=name,Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=now});
a.Actor=actor;a.OrgId=org;a.OwnerUuid=actor+1;a.Login=login;a.Name=name;a.Joined=now;a.Cash=0;a.Money=0;
string owner="char_"+actor;
for(int i=0;i<4;i++){var r=source[i];r.DataId=owner;r.AutoId=db.InsertWithInt32Identity(r);}
var before=new FractionResourceSnapshot(100,30,5);q.Stock=before;
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
ItemsData[] Scope()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
int Count()=>Scope().Where(x=>x.Location=="inventory"&&x.ItemId==13).Sum(x=>x.ItemCount??0);
bool Unchanged()=>OrganizationResourceStore.Read(db,org)==before&&Count()==15&&FactionResourceTransferStore.EqualScope(source,Scope())&&!db.GetTable<OrganizationResourceReceipt>().Any(r=>r.Operation==token);
ResourceTransferStatus Settle(out OrganizationResourceResult result,int amount=7,Guid? operation=null,FractionResourceSnapshot? baseline=null,IReadOnlyList<ItemsData> rows=null)=>
    OrganizationResourceStore.Settle(db,q,operation??op,amount,baseline??before,rows??source,now,out result);
try
{
    Check(Unchanged()&&OrganizationResourceStore.Valid(q),"exact independent organization fixture");
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Drugs,-1).Update();var invalid=OrganizationResourceStore.Read(db,org);var corrupt=new FractionResourceState();
    Check(invalid.HasValue&&!invalid.Value.Valid&&!corrupt.Initialize(invalid.Value)&&corrupt.Frozen&&corrupt.Current.Drugs==-1&&!OrganizationResourceStore.Save(db,org,invalid.Value,before),"invalid legacy resource tuple kept visible and frozen, not reset");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Drugs,30).Update();
    a.Login+="X";Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"wrong account");a.Login=login;
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.IsOpen,(sbyte?)0).Update();Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"closed family stock");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.IsOpen,(sbyte?)1).Update();
    db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Rank,(sbyte?)1).Update();Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"exact stale family rank");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Rank,(sbyte?)0).Update();
    using(var rev=new ServerBD("MainDB"))
    {using var tx=rev.BeginTransaction();rev.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Id,org+1).Update();var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return OrganizationResourceStore.Settle(conn,q,op,7,before,source,now,out _);});await Task.Delay(50);tx.Commit();Check(await waiting==ResourceTransferStatus.Rejected&&Unchanged(),"concurrent exact membership revocation wins");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Id,org).Update();}
    Check(Settle(out _,baseline:new FractionResourceSnapshot(99,30,5))==ResourceTransferStatus.StockConflict&&Unchanged(),"stale full resource baseline");
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.MedKits,6).Update();Check(Settle(out _)==ResourceTransferStatus.StockConflict&&Count()==15,"stale unrelated persisted counter refuses entire tuple");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.MedKits,5).Update();
    var stale=source.Select(FactionResourceTransferStore.Copy).ToArray();stale[0].ItemCount++;Check(Settle(out _,rows:stale)==ResourceTransferStatus.ReloadRequired&&Unchanged(),"exact stale slot count rejected");
    db.ItemsData.Where(x=>x.AutoId==source[0].AutoId).Set(x=>x.DataId,"CHAR_"+actor).Update();Check(Settle(out _)==ResourceTransferStatus.ReloadRequired,"casing alias owner not silently dropped");db.ItemsData.Where(x=>x.AutoId==source[0].AutoId).Set(x=>x.DataId,owner).Update();
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_resource_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test failure'");
    try{bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back exact inventory and all resources");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    var cashPending=new OrganizationCashReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+10001,OrgId=org,OwnerUuid=a.OwnerUuid,Login=tag+"other",Name="Other_User",OfficeUpgrade=0,Direction=2,Amount=1,StockEpoch=1,CashBefore=10,CashAfter=9,MoneyPersistedBefore=100,MoneyBefore=100,MoneyAfter=101,Created=now};
    cashPending.Actor=actor;db.Insert(cashPending);Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"same actor unknown cash receipt prevents resource transfer");db.GetTable<OrganizationCashReceipt>().Where(r=>r.Operation==cashPending.Operation).Delete();
    cashPending.Actor=actor+10001;db.Insert(cashPending);OrganizationResourceResult completed=null;
    try
    {
        var ops=new[]{op,Guid.NewGuid()};using var start=new ManualResetEventSlim();
        var tasks=ops.Select(key=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();var status=OrganizationResourceStore.Settle(conn,q,key,7,before,source,now,out var res);return (status,res);})).ToArray();start.Set();var outcomes=await Task.WhenAll(tasks);
        Check(outcomes.Count(x=>x.status==ResourceTransferStatus.Applied)==1,"competing resource drafts settle exactly one despite separate family cash pending");
        completed=outcomes.Single(x=>x.status==ResourceTransferStatus.Applied).res;op=Guid.Parse(completed.Receipt.Operation);
        Check(OrganizationResourceStore.Read(db,org)==new FractionResourceSnapshot(107,30,5)&&Count()==8,"deposit conserves exact amount and no unrelated counter change");
    }
    finally{db.GetTable<OrganizationCashReceipt>().Where(r=>r.Operation==cashPending.Operation).Delete();}
    Check(OrganizationResourceStore.HasPending(db,actor,org)&&!OrganizationResourceStore.Save(db,org,new FractionResourceSnapshot(107,30,5),new FractionResourceSnapshot(108,30,5)),"pending receipt blocks exact async save");
    var receipt=completed.Receipt;receipt.Amount++;Check(!OrganizationResourceStore.MarkPublished(db,receipt),"wrong acknowledgment rejected");receipt.Amount--;
    receipt.Created=receipt.Created.AddSeconds(1);Check(!OrganizationResourceStore.MarkPublished(db,receipt),"wrong receipt timestamp rejected");receipt.Created=receipt.Created.AddSeconds(-1);
    db.ItemsData.Where(x=>x.AutoId==source[1].AutoId).Set(x=>x.ItemCount,9).Update();Check(!OrganizationResourceStore.Reconcile(db,receipt),"divergent durable inventory blocks startup proof");db.ItemsData.Where(x=>x.AutoId==source[1].AutoId).Set(x=>x.ItemCount,8).Update();
    Check(OrganizationResourceStore.Reconcile(db,receipt)&&!OrganizationResourceStore.Reconcile(db,receipt)&&!OrganizationResourceStore.HasPending(db,actor,org),"exact startup reconciliation without grant replay");
    Check(!OrganizationResourceStore.Save(db,org,before,new FractionResourceSnapshot(999,30,5))&&OrganizationResourceStore.Read(db,org)==new FractionResourceSnapshot(107,30,5),"old asynchronous full tuple cannot overwrite durable resource exchange");
    q.Stock=new FractionResourceSnapshot(107,30,5);q.Direction=StockMoneyDirection.Take;var current=Scope();
    Check(Settle(out _,operation:op,baseline:q.Stock,rows:current)==ResourceTransferStatus.Rejected,"old operation replay denies");
    Check(Settle(out var restored,amount:7,operation:Guid.NewGuid(),baseline:q.Stock,rows:current)==ResourceTransferStatus.Applied&&Count()==15&&OrganizationResourceStore.Read(db,org)==before&&OrganizationResourceStore.MarkPublished(db,restored.Receipt),"separate legitimate withdrawal atomic and ACK once");
    Console.WriteLine($"{checks} organization resource checks passed.");
}
finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationResourceReceipt>().Where(r=>r.Actor==actor).Delete();db.ItemsData.Where(x=>x.DataId==owner||x.DataId=="CHAR_"+actor).Delete();db.Orgranks.Where(m=>m.Uuid==actor).Delete();db.Organizations.Where(o=>o.Organization==org).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();}
