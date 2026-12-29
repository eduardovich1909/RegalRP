using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(FurnitureTradeStore.TryBalance(2,101,1000,100,out int cash,out ulong earned,out int price)&&price==76&&cash==1076&&earned==176,"original rounded 75 percent resale and earned");
Check(!FurnitureTradeStore.TryBalance(2,int.MaxValue,int.MaxValue,0,out _,out _,out _),"wallet overflow rejected");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var cfg=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
cfg.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(cfg.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{cfg});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="HU"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',10000,100,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
int house=1300000+actor,garage=house+1,bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=77});
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house.ToString(),Owner=name,Type=2,Position="{}",Price=20000,Garage=garage,Bank=bank,Roommates="{\"Other_User\":{\"isPark\":true}}",Locked=0,Healkit=1,Alarm=0});

db.Insert(new Furnitures{Uuid=house,Furniture="{}",Data="{}",Access="[]"});
var p=new HouseUpgradeQuote{Actor=actor,Login=login,Owner=name,House=house,Type=2,MarketPrice=20000,Bank=bank,Garage=garage,Epoch=1,Action=4,Healkit=true,Alarm=false};
var q=new FurnitureTradeQuote{Property=p,Mode=0,Id=0,Name="Взломостойкий сейф",Model="p_secret_weapon_02",CatalogPrice=1000,Before="{}",Storage=true};
var op=Guid.NewGuid();
FurnitureTradeReceipt Buy(int cash=10000,ulong earned=100)=>FurnitureTradeStore.Settle(db,q,op,cash,earned,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==10000&&db.Furniture.Single(x=>x.Uuid==house).Furniture=="{}";
try{
Check(FurnitureTradeStore.Valid(q)&&Clean(),"exact owned home furniture fixture");
q.Id=1;Check(Buy()==null&&Clean(),"noncanonical first free id rejected");q.Id=0;
q.Mode=1;Check(Buy()==null&&Clean(),"cash store does not authorize barter");q.Mode=0;
int itemId=db.InsertWithInt32Identity(new ItemsData{DataId=FurnitureTradeStore.StorageOwner(house,0),Location="furniture",ItemId=19,ItemCount=1,SlotId=0,ItemData="test"});
try{Check(Buy()==null&&Clean()&&db.ItemsData.Any(x=>x.AutoId==itemId),"nonempty reused storage denied without deletion");}finally{db.ItemsData.Where(x=>x.AutoId==itemId).Delete();}
db.Insert(new Furnitures{Uuid=house,Furniture="{}",Data="{}",Access="[]"});
Check(Buy()==null,"ambiguous duplicated legacy furniture row rejected");db.Furniture.Where(x=>x.Uuid==house).Delete();db.Insert(new Furnitures{Uuid=house,Furniture="{}",Data="{}",Access="[]"});
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON furniture_trade_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back item and wallet");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return FurnitureTradeStore.Settle(conn,q,op,10000,100,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent purchase exactly once");var r=race.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==9000&&db.Furniture.Single(x=>x.Uuid==house).Furniture==r.After&&r.Id==0&&r.CashAfter==9000,"exact cash grant and cache snapshot");
Check(Buy()==null&&FurnitureTradeStore.HasPending(db,actor,house),"pending and replay before ACK");
var release=new HouseReleaseSnapshot{Id=house,Uuid=actor,Type=2,Price=20000,BankId=bank,Balance=77,GarageId=garage,GarageBaseType=0,GarageUpgrade=-1,GarageSlots="{}",Owner=name,Login=login,BankHolder=tag,Roommates="{\"Other_User\":{\"isPark\":true}}"};
using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted)){Check(!HouseReleaseStore.ResetAssetWithinTransaction(db,release),"actual pending furniture blocks release");}

Check(FurnitureTradeStore.Reconcile(db,r),"exact purchase startup ACK");
q.Before=r.After;q.Id=1;op=Guid.NewGuid();Check(Buy(9000)==null,"second burglar-proof safe rejected");
q.Id=0;q.Mode=2;
q.Before=q.Before.Replace("\"IsSet\":false","\"IsSet\":true");Check(Buy(9000)==null,"placed furniture cannot sell");q.Before=r.After;
itemId=db.InsertWithInt32Identity(new ItemsData{DataId=FurnitureTradeStore.StorageOwner(house,0),Location="furniture",ItemId=19,ItemCount=1,SlotId=0,ItemData="test"});
try{Check(Buy(9000)==null&&db.ItemsData.Any(x=>x.AutoId==itemId),"sale refuses stored items");}finally{db.ItemsData.Where(x=>x.AutoId==itemId).Delete();}
r=Buy(9000,120);
Check(r!=null&&r.CashAfter==9750&&r.EarnedAfter==870&&db.Characters.Single(x=>x.Uuid==actor).Earnedmoney==870&&db.Furniture.Single(x=>x.Uuid==house).Furniture=="{}","exact sale wallet, monotonic earned, furniture removed");
Check(FurnitureTradeStore.Reconcile(db,r)&&!FurnitureTradeStore.MarkPublished(db,r),"sale exact recovery no replay");
Console.WriteLine($"{checks} furniture cash/sale checks passed.");
}finally{db.GetTable<FurnitureTradeReceipt>().Where(x=>x.Actor==actor).Delete();db.Furniture.Where(x=>x.Uuid==house).Delete();db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
