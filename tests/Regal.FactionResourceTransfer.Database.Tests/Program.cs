using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
int checks=0;
void Check(bool pass,string name){if(!pass)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var auth=new FuelAuthoritySnapshot{Uuid=100,Login="test",Name="Test_User",FractionId=1,Rank=2,DepartmentId=0,DepartmentRank=0,
    Access="[]",Lock="[]",RankAccess="{\"1\":[],\"2\":[]}",Departments="{}",Joined=DateTime.UtcNow};
var q=new ResourceTransferSnapshot{Authority=auth,Kind=FractionResourceKind.Materials,Direction=StockMoneyDirection.Put,Stock=new FractionResourceSnapshot(100,30,5),StockEpoch=1,Open=true};
ItemsData Row(int id,int slot,int n,short item=13,string location="inventory",string data="")=>new ItemsData{AutoId=id,DataId="char_"+auth.Uuid,Location=location,SlotId=(short)slot,ItemId=item,ItemData=data,ItemCount=n};
var source=new[]{Row(1,0,5),Row(2,1,10),Row(3,2,1,1),Row(4,0,5,13,"fastSlots")};
Check(FactionResourceTransferStore.TryPlan(q,7,source,out var dep)&&dep.StockAfter.Materials==107&&dep.Changes.Count==2&&dep.InventoryBefore==15&&dep.InventoryAfter==8&&dep.Changes[0].After==null&&dep.Changes[1].After.ItemCount==8,"deposit consumes exact sorted inventory rows not fast slots");
Check(!FactionResourceTransferStore.TryPlan(q,16,source,out _),"deposit cannot consume fast slots to make up inventory shortfall");
Check(!FactionResourceTransferStore.TryPlan(q,0,source,out _),"zero rejects");
q.Stock=new FractionResourceSnapshot(180000,30,5);Check(!FactionResourceTransferStore.TryPlan(q,1,source,out _),"material stock existing cap");q.Stock=new FractionResourceSnapshot(100,30,5);
q.Direction=StockMoneyDirection.Take;Check(FactionResourceTransferStore.TryPlan(q,7,source,out var take)&&take.StockAfter.Materials==93&&take.Changes.Count==1&&take.Changes[0].After.ItemCount==12,"withdraw merges exact compatible stack");
Check(!FactionResourceTransferStore.TryPlan(q,101,source,out _),"insufficient stock");
Check(!FactionResourceTransferStore.TryPlan(q,1,new[]{Row(5,0,4000,13,"fastSlots")},out _),"carrying cap includes nontrade character location");
Check(!FactionResourceTransferStore.TryPlan(q,1,Enumerable.Range(0,100).Select(i=>Row(100+i,i,1,2)).ToArray(),out _),"full inventory denies without partial grant");
Check(!FactionResourceTransferStore.TryPlan(q,1,new[]{Row(1,0,5),Row(2,0,5)},out _),"ambiguous slot rejects");
q.Direction=StockMoneyDirection.Put;Check(!FactionResourceTransferStore.TryPlan(q,1,new[]{Row(1,0,5,13,"inventory","custom")},out _),"nonstandard metadata cannot be silently discarded");
q.Direction=StockMoneyDirection.Take;auth.Rank=1;Check(!FactionResourceTransferStore.TryPlan(q,1,source,out _),"ordinary rank cannot take without grant");q.Direction=StockMoneyDirection.Put;Check(FactionResourceTransferStore.TryPlan(q,1,source,out _),"ordinary rank can deposit");auth.Rank=2;
q.Kind=FractionResourceKind.Drugs;q.Stock=new FractionResourceSnapshot(100,10000,5);Check(!FactionResourceTransferStore.TryPlan(q,1,new[]{Row(1,0,5,14)},out _),"drug stock cap");
q.Kind=FractionResourceKind.Medkits;q.Stock=new FractionResourceSnapshot(100,30,int.MaxValue);Check(!FactionResourceTransferStore.TryPlan(q,1,new[]{Row(1,0,5,1)},out _),"medkit signed bound checked");
q.Kind=FractionResourceKind.Materials;q.Direction=StockMoneyDirection.Put;q.Stock=new FractionResourceSnapshot(100,30,5);
Check(!FactionResourceTransferStore.PendingScopeSafe(new[]{1},new[]{1,2},"char_100",new[]{(2,(string)null)}),"unmatched queued deletion identified by old persisted owner");
Check(!FactionResourceTransferStore.PendingScopeSafe(new[]{1},new[]{1,2},"char_100",new[]{(2,"char_200")}),"unmatched queued move out identified by old persisted owner");
Check(!FactionResourceTransferStore.PendingScopeSafe(new[]{1},new[]{1},"char_100",new[]{(2,"char_100")}),"unmatched queued move into owner rejects");
Check(FactionResourceTransferStore.PendingScopeSafe(new[]{1},new[]{1},"char_100",new[]{(1,"char_100"),(3,"char_300")}),"exact captured update and unrelated pending owner can proceed");
var p=new object();var account=new object();var character=new object();var session=new object();var member=new object();var faction=new object();var shape=new object();var issued=DateTime.UtcNow;
var menuStore=new StockMenuIntentStore();
var menu=new StockMenuSnapshot{Authority=auth,StockEpoch=q.StockEpoch,Open=true};
var menuToken=menuStore.Issue(menu,p,account,character,session,member,faction,shape,issued);
Check(menuToken!=null&&menuToken.Matches(menu,p,account,character,session,member,faction,shape,issued),"generic stock menu binds shape/authority, not treasury");
Check(!menuToken.Matches(menu,p,account,character,session,member,faction,new object(),issued),"generic stock menu rejects different shape");
Check(menuStore.Take(auth.Uuid,menuToken.Token,p,account,character,new object(),issued)==null&&menuStore.Take(auth.Uuid,menuToken.Token,p,account,character,session,issued)==menuToken&&
 menuStore.Take(auth.Uuid,menuToken.Token,p,account,character,session,issued)==null,"menu one use and exact session");
var drafts=new ResourceTransferIntentStore();var draft=drafts.Issue(q,source,p,account,character,session,member,faction,shape,issued);
Check(draft!=null&&draft.Matches(q,source,p,account,character,session,member,faction,shape,issued),"resource draft binds exact inventory scope");
source[0].ItemCount++;Check(!draft.Matches(q,source,p,account,character,session,member,faction,shape,issued),"stale slot count invalidates immutable draft");source[0].ItemCount--;
q.StockEpoch++;Check(!draft.Matches(q,source,p,account,character,session,member,faction,shape,issued),"close/reopen invalidates resource draft");q.StockEpoch--;
Check(drafts.Take(auth.Uuid,draft.Token,p,account,character,session,issued.AddMinutes(2))==null,"resource draft expiry");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable localhost non3306 regal_exam_test.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="FR"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";var now=DateTime.Now;
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'User',1000,'','[]',0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
const int fid=1;string empty="[]",deps="{}";auth.Uuid=actor;auth.Login=login;auth.Name=name;auth.Joined=now;
var old=db.Fractions.Single(f=>f.Id==fid);var oldRanks=db.Fractionranks.Where(r=>r.Fraction==fid).ToArray();
var baseline=new FractionResourceSnapshot(90,30,5);
db.Fractions.Where(f=>f.Id==fid).Set(f=>f.Mats,baseline.Materials).Set(f=>f.Drugs,baseline.Drugs).Set(f=>f.Medkits,baseline.Medkits).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==fid).Delete();db.Insert(new Fractionranks{Fraction=fid,Rank=1,Name="Member",Access=empty});db.Insert(new Fractionranks{Fraction=fid,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=actor,Name=name,Id=fid,Rank=2,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
string owner="char_"+actor;
foreach(var item in new[]{Row(0,0,5),Row(0,1,10),Row(0,2,1,1),Row(0,0,5,13,"fastSlots")})db.InsertWithInt32Identity(item);
ItemsData[] Read()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
var rows=Read();string beforeHash=FactionResourceTransferStore.ScopeHash(rows);
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
ResourceTransferStatus Settle(out ResourceTransferResult result,Guid? operation=null,int amount=7,FractionResourceSnapshot? expected=null)=>FactionResourceTransferStore.Settle(db,q,operation??op,amount,expected??baseline,rows,now,out result);
bool Unchanged()=>FractionResourceStore.Read(db,fid)==baseline&&FactionResourceTransferStore.ScopeHash(Read())==beforeHash&&!db.GetTable<FactionResourceTransferReceipt>().Any(r=>r.Operation==token);
try
{
 Check(Unchanged(),"exact durable resource and inventory fixture");
 db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"persisted role change invalidates exact deposit draft too");db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
 using(var revoke=new ServerBD("MainDB"))
 {
    using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,1).Update();
    var waiting=Task.Run(()=>{using var conn=new ServerBD("MainDB");return FactionResourceTransferStore.Settle(conn,q,op,7,baseline,rows,now,out _);});
    await Task.Delay(50);tx.Commit();
    Check(await waiting==ResourceTransferStatus.Rejected&&Unchanged(),"concurrent role revoke wins before old draft");
    db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Rank,2).Update();
 }
 var first=rows.Single(x=>x.Location=="inventory"&&x.SlotId==0);
 db.ItemsData.Where(x=>x.AutoId==first.AutoId).Set(x=>x.ItemCount,4).Update();Check(Settle(out _)==ResourceTransferStatus.ReloadRequired&&FractionResourceStore.Read(db,fid)==baseline,"stale item count rejects");db.ItemsData.Where(x=>x.AutoId==first.AutoId).Set(x=>x.ItemCount,5).Update();
 var alias=Row(0,5,1);alias.DataId=owner.ToUpperInvariant();int aliasId=db.InsertWithInt32Identity(alias);
 try{Check(Settle(out _)==ResourceTransferStatus.ReloadRequired&&FractionResourceStore.Read(db,fid)==baseline,"noncanonical case alias cannot appear as empty inventory");}finally{db.ItemsData.Where(x=>x.AutoId==aliasId).Delete();}
 var trade=new InventoryTradeRow{Id=Guid.NewGuid().ToString("N"),First=actor,Second=actor+1,State=0,FirstCash=0,SecondCash=0};db.Insert(trade);
 try{Check(Settle(out _)==ResourceTransferStatus.Rejected&&Unchanged(),"active inventory trade blocks resource transfer");}finally{db.GetTable<InventoryTradeRow>().Where(x=>x.Id==trade.Id).Delete();}
 Check(Settle(out _,expected:new FractionResourceSnapshot(90,29,5))==ResourceTransferStatus.StockConflict&&Unchanged(),"stale unrelated persisted counter rejects");
 db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON faction_resource_transfer_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced receipt rollback'; END IF; END");
 try { bool failed=false;try{Settle(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back exact inventory decrement and stock"); } finally {db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
 var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return FactionResourceTransferStore.Settle(conn,q,op,7,baseline,rows,now,out _);}catch(MySqlConnector.MySqlException){return ResourceTransferStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return ResourceTransferStatus.Rejected;}})));
 var receipt=db.GetTable<FactionResourceTransferReceipt>().Single(r=>r.Operation==token);
 Check(race.Count(x=>x==ResourceTransferStatus.Applied)==1&&FractionResourceStore.Read(db,fid)==new FractionResourceSnapshot(107,30,5)&&Read().Where(x=>x.ItemId==13&&x.Location=="inventory").Sum(x=>x.ItemCount)==8&&!receipt.Published,"one exact conserved deposit includes authorized prior dirty stock");
 rows=Read();baseline=q.Stock=new FractionResourceSnapshot(107,30,5);q.Direction=StockMoneyDirection.Take;
 Check(Settle(out _,Guid.NewGuid())==ResourceTransferStatus.Rejected&&FactionResourceTransferStore.HasPending(db,actor+1,fid)&&FactionResourceTransferStore.HasPending(db,actor,2)&&!FactionResourceTransferStore.HasPending(db,actor+1,2),"pending receipt blocks exact actor and faction only");
 receipt.AfterHash="bad";Check(!FactionResourceTransferStore.MarkPublished(db,receipt),"wrong ack rejects");receipt=db.GetTable<FactionResourceTransferReceipt>().Single(r=>r.Operation==token);
 Check(FactionResourceTransferStore.MarkPublished(db,receipt)&&!FactionResourceTransferStore.MarkPublished(db,receipt)&&Settle(out _)==ResourceTransferStatus.Rejected,"exact ack and old replay");
 Check(Settle(out var withdrawal,Guid.NewGuid(),7)==ResourceTransferStatus.Applied&&withdrawal.Receipt.InventoryAfter==15&&FractionResourceStore.Read(db,fid)==new FractionResourceSnapshot(100,30,5)&&
    Read().Where(x=>x.ItemId==13&&x.Location=="inventory").Sum(x=>x.ItemCount)==15,"withdraw conserves opposite delta");
 Check(FactionResourceTransferStore.MarkPublished(db,withdrawal.Receipt),"withdraw exact ack");
 // Force an empty-slot path with no compatible main-inventory stack.
 db.ItemsData.Where(x=>x.DataId==owner&&x.Location=="inventory"&&x.ItemId==13).Delete();
 rows=Read();baseline=q.Stock=new FractionResourceSnapshot(100,30,5);q.Direction=StockMoneyDirection.Take;
 var newOp=Guid.NewGuid();string newToken=newOp.ToString("N");var oldScope=FactionResourceTransferStore.ScopeHash(rows);
 db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON faction_resource_transfer_receipts FOR EACH ROW BEGIN IF NEW.operation='{newToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced new slot rollback'; END IF; END");
 try{bool failed=false;try{Settle(out _,newOp,20);}catch(Exception){failed=true;}Check(failed&&FactionResourceTransferStore.ScopeHash(Read())==oldScope&&FractionResourceStore.Read(db,fid)==baseline,"withdraw new slot and counter both roll back");}
 finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
 Check(Settle(out var fresh,newOp,20)==ResourceTransferStatus.Applied&&fresh.Plan.Changes.Single().Before==null&&fresh.Plan.Changes.Single().After.AutoId>0&&
    fresh.Receipt.InventoryAfter==20&&FractionResourceStore.Read(db,fid)==new FractionResourceSnapshot(80,30,5)&&Read().Any(x=>x.AutoId==fresh.Plan.Changes.Single().After.AutoId&&x.ItemCount==20),
    "new slot receives durable exact SQL identity and opposite counter delta");
 Check(FactionResourceTransferStore.MarkPublished(db,fresh.Receipt),"new identity exact ack");

}
finally
{
 db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<FactionResourceTransferReceipt>().Where(r=>r.Actor==actor).Delete();db.ItemsData.Where(x=>x.DataId==owner).Delete();db.Fracranks.Where(r=>r.Uuid==actor).Delete();
 db.Fractionranks.Where(r=>r.Fraction==fid).Delete();foreach(var rank in oldRanks)db.Insert(rank);db.Fractions.Where(f=>f.Id==fid).Set(f=>f.Mats,old.Mats).Set(f=>f.Drugs,old.Drugs).Set(f=>f.Medkits,old.Medkits).Set(f=>f.Departments,old.Departments).Update();
 db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} resource transfer checks passed");
