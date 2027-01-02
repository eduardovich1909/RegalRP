using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="CW"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
var now=DateTime.Now;
int Actor(string last,int money)
{
    db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,@last,@cash,'','[]',0)",new DataParameter("first",tag),new DataParameter("last",last),new DataParameter("cash",money));
    return db.Execute<int>("SELECT LAST_INSERT_ID()");
}
int buyer=Actor("Buyer",5000),ownerId=Actor("Owner",100);
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=buyer,Character2=-1,Character3=-2,Characters=$"[{buyer},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=500});
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=200}),shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
db.Characters.Where(c=>c.Uuid==ownerId).Set(c=>c.Bank,bank).Update();
int biz=Random.Shared.Next(2000000,20000000);
const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"Маски\",\"Ordered\":false},{\"Price\":8,\"Lefts\":7,\"Name\":\"Other\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=11,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
string scope="char_"+buyer;
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Gender,(sbyte?)1).Update();
var q=new ClothesPurchaseQuote{Actor=buyer,Login=login,Name=buyerName,Gender=true,Category="Masks",CatalogId=2,Texture=0,ItemId=-1,AccessorySlot=1,CatalogPrice=100,Markup=100,Price=100,Stock=80,Quantity=1,BizId=biz,BizType=11,BizBankId=shopBank,Owner=owner,Product="Маски"};
var rows=Array.Empty<ItemsData>();Guid op=Guid.NewGuid();
ClothesPurchaseResult Buy()=>ClothesPurchaseStore.Buy(db,q,op,5000,500,stock,bank,200,rows,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&db.Accounts.Single(x=>x.Login==login).Redbucks==500&&db.Money.Single(x=>x.Id==bank).Balance==200&&db.Businesses.Single(x=>x.Id==biz).Products==stock&&!db.ItemsData.Any(x=>x.DataId==scope)&&db.Businesshistory.Count(x=>x.Bizid==biz)==0;
try{
Check(ClothesPurchaseRules.TryPrice(false,"Masks",15000,100,out int price,out int qty)&&price==15000&&qty==6,"original mask six-stock tariff and one price");
Check(ClothesPurchaseRules.TryPrice(false,"Hat",100,100,out price,out qty)&&price==100&&qty==8,"original clothes stock rounding");
Check(ClothesPurchaseRules.Valid(q)&&ClothesPurchaseStore.Plan(q,rows)?.Location=="inventory","empty accessory purchase still grants inventory, no auto-equip");
var full=Enumerable.Range(0,100).Select(i=>new ItemsData{AutoId=1000000+i,DataId=scope,Location="inventory",SlotId=(short)i,ItemId=1,ItemCount=1,ItemData=""}).ToArray();
Check(ClothesPurchaseStore.Plan(q,full)==null,"full base inventory denies clothing grant even with empty equipment");
foreach(var filled in full){filled.AutoId=0;db.InsertWithInt32Identity(filled);}
rows=db.ItemsData.Where(x=>x.DataId==scope).ToArray();
Check(rows.Length==100&&Buy()==null&&db.ItemsData.Count(x=>x.DataId==scope)==100&&db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&
      db.Accounts.Single(x=>x.Login==login).Redbucks==500&&db.Businesses.Single(x=>x.Id==biz).Products==stock&&
      db.Money.Single(x=>x.Id==bank).Balance==200&&!db.GetTable<ClothesPurchaseReceipt>().Any(x=>x.Actor==buyer),
      "full persisted inventory rejects exact purchase before cash, stock, or receipt mutation");
db.ItemsData.Where(x=>x.DataId==scope).Delete();rows=Array.Empty<ItemsData>();Check(Clean(),"only test fill removed after full rejection");
Check(!ClothesPurchaseRules.TryPrice(false,"Hat",int.MaxValue,int.MaxValue,out _,out _),"price overflow rejected");
q.Price=1;Check(Buy()==null&&Clean(),"server price mismatch denied");q.Price=100;
q.Category="Hat";Check(Buy()==null&&Clean(),"wrong menu product/type denied");q.Category="Masks";
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON clothes_purchase_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"grant/stock/cash/bank/history rollback");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return ClothesPurchaseStore.Buy(d,q,op,5000,500,stock,bank,200,rows,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact clothing grant once");var result=race.Single(x=>x!=null);
Check(result.Cash==4900&&result.Rb==500&&result.Bank==300&&result.Stock==79&&result.Item.Location=="inventory"&&db.Businesshistory.Count(x=>x.Bizid==biz)==1,"mask-only stock and one profit, exact grant");
Check(Buy()==null&&ClothesPurchaseStore.Reconcile(db,result.Receipt)&&!ClothesPurchaseStore.Reconcile(db,result.Receipt),"replay rejected and exact receipt ack");
var firstItem=FactionResourceTransferStore.Copy(result.Item);var firstEquipment=FactionResourceTransferStore.Copy(firstItem);firstEquipment.Location="accessories";firstEquipment.SlotId=1;
Check(InventoryMoveStore.Move(db,firstItem,null,null,firstEquipment,scope,"accessories",1),"explicit equip after first inventory purchase retains identity");
q.Stock=79;q.CatalogId=3;q.Texture=1;
Check(ClothesPurchaseStore.Buy(db,q,Guid.NewGuid(),4900,500,result.Products,bank,300,Array.Empty<ItemsData>(),now)==null&&db.ItemsData.Count(x=>x.DataId==scope)==1,"stale empty accessory/inventory scope denies fresh payment");
rows=db.ItemsData.Where(x=>x.DataId==scope).ToArray();
Check(ClothesPurchaseStore.Plan(q,rows)?.Location=="inventory","occupied accessory preserved, new one goes inventory");
result=ClothesPurchaseStore.Buy(db,q,Guid.NewGuid(),4900,500,result.Products,bank,300,rows,now);
Check(result!=null&&result.Item.Location=="inventory"&&db.ItemsData.Count(x=>x.DataId==scope)==2&&result.Bank==400&&ClothesPurchaseStore.Reconcile(db,result.Receipt),"second legitimate mask purchase no worn garment loss");
// Reuse the exact purchased negative ItemId and metadata, not a replacement
// grant. Exercise the same durable Move path used by both drag and ItemsUse.
var bought=FactionResourceTransferStore.Copy(result.Item);
var worn=db.ItemsData.Single(x=>x.DataId==scope&&x.Location=="accessories"&&x.SlotId==1);
var nextWorn=FactionResourceTransferStore.Copy(bought);nextWorn.Location="accessories";nextWorn.SlotId=1;
var nextInventory=FactionResourceTransferStore.Copy(worn);nextInventory.Location="inventory";nextInventory.SlotId=bought.SlotId;
Check(InventoryMoveStore.Move(db,bought,worn,nextInventory,nextWorn,scope,"accessories",1),"purchased signed clothing equips by atomic ID-preserving swap");
Check(!InventoryMoveStore.Move(db,bought,worn,nextInventory,nextWorn,scope,"accessories",1),"stale purchased clothing move replay cannot swap twice");
var removed=FactionResourceTransferStore.Copy(nextWorn);removed.Location="inventory";removed.SlotId=2;
Check(InventoryMoveStore.Move(db,nextWorn,null,null,removed,scope,"inventory",2),"equipped clothing removal keeps original identity");
Check(db.ItemsData.Count(x=>x.DataId==scope)==2&&db.ItemsData.Single(x=>x.AutoId==bought.AutoId).ItemData==bought.ItemData&&
      db.ItemsData.Single(x=>x.AutoId==worn.AutoId).ItemData==worn.ItemData&&db.Characters.Single(x=>x.Uuid==buyer).Money==4800,
      "equip/remove keeps exactly both purchased identities, original metadata and wallets");

rows=db.ItemsData.Where(x=>x.DataId==scope).ToArray();q.Donate=true;q.BizId=-1;q.BizType=0;q.BizBankId=0;q.Owner=null;q.Product=null;q.Markup=0;q.Stock=0;q.Quantity=0;q.CatalogPrice=50;q.Price=50;q.Category="Bugs";q.ItemId=-5;q.AccessorySlot=8;q.CatalogId=1;q.Texture=0;
Check(ClothesPurchaseStore.Buy(db,q,Guid.NewGuid(),4800,499,null,0,0,rows,now)==null,"stale premium balance rejected");
result=ClothesPurchaseStore.Buy(db,q,Guid.NewGuid(),4800,500,null,0,0,rows,now);
Check(result!=null&&result.Cash==4800&&result.Rb==450&&result.Item.ItemId==-5&&result.Item.Location=="inventory"&&db.Money.Single(x=>x.Id==bank).Balance==400,
      "premium bag exact RB and inventory item, no appearance dependency or cash effects");
// Materialize a receipt in the exact pre-change legacy auto-equipped shape
// in this disposable database only. Recovery must still recognize its exact
// identity/scope without charging again, deleting gear or forcing inventory.
var legacy=result.Receipt;legacy.Location="accessories";legacy.Slot=8;
Check(db.ItemsData.Where(x=>x.AutoId==result.Item.AutoId&&x.DataId==scope).Set(x=>x.Location,"accessories").Set(x=>x.SlotId,(short?)8).Update()==1,"legacy receipt fixture exact item retained");
legacy.ScopeAfter=FactionResourceTransferStore.ScopeHash(db.ItemsData.Where(x=>x.DataId==scope).ToArray());
Check(db.GetTable<ClothesPurchaseReceipt>().Where(x=>x.Operation==legacy.Operation&&!x.Published).Set(x=>x.Location,legacy.Location).Set(x=>x.Slot,legacy.Slot).Set(x=>x.ScopeAfter,legacy.ScopeAfter).Update()==1,
      "legacy receipt fixture still unpaid publication, original settlement unchanged");
Check(ClothesPurchaseStore.Reconcile(db,legacy)&&!ClothesPurchaseStore.Reconcile(db,legacy)&&db.Accounts.Single(x=>x.Login==login).Redbucks==450&&
      db.ItemsData.Single(x=>x.AutoId==result.Item.AutoId).Location=="accessories","exact prior accessory receipt reconciles once without moving or paying again");
rows=db.ItemsData.Where(x=>x.DataId==scope).ToArray();Check(ClothesPurchaseStore.Plan(q,rows)==null,"legacy one ordinary backpack rule preserved");
// Catalog identifiers from the public configuration, not native drawable values.
// Price fixture is independent of real shop pricing; real owner data is absent.
int rb=450;
foreach(var sample in new[]{("Hat",-12,0,151,4),("Shoes",-6,13,119,0),("Legs",-4,9,137,0),("Undershort",-8,6,379,1)})
{
    q.Category=sample.Item1;q.ItemId=sample.Item2;q.AccessorySlot=sample.Item3;q.CatalogId=sample.Item4;q.Texture=sample.Item5;
    rows=db.ItemsData.Where(x=>x.DataId==scope).ToArray();
    result=ClothesPurchaseStore.Buy(db,q,Guid.NewGuid(),4800,rb,null,0,0,rows,now);
    Check(result!=null&&result.Item.Location=="inventory"&&result.Item.ItemData==$"{sample.Item4}_{sample.Item5}_True"&&result.Rb==rb-50&&ClothesPurchaseStore.Reconcile(db,result.Receipt),
        $"catalog {sample.Item1} purchase commits exact signed item and metadata to inventory despite empty equipment");
    rb-=50;
    var owned=FactionResourceTransferStore.Copy(result.Item);var equip=FactionResourceTransferStore.Copy(owned);equip.Location="accessories";equip.SlotId=(short)sample.Item3;
    Check(InventoryMoveStore.Move(db,owned,null,null,equip,scope,"accessories",(short)sample.Item3)&&
        db.ItemsData.Single(x=>x.AutoId==owned.AutoId).ItemData==owned.ItemData,"explicit equip of exact catalog item is independent of purchase");
}
Check(db.Characters.Single(x=>x.Uuid==buyer).Money==4800&&db.Accounts.Single(x=>x.Login==login).Redbucks==250&&db.ItemsData.Count(x=>x.DataId==scope)==7,"all four exact items and prior clothing survive; only four explicit fixture fees");
Console.WriteLine($"{checks} clothes purchase database checks passed.");
}finally{db.GetTable<ClothesPurchaseReceipt>().Where(x=>x.Actor==buyer).Delete();db.ItemsData.Where(x=>x.DataId==scope).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
