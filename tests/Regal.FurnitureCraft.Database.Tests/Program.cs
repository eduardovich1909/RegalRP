using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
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

ItemsData Item(short type,int count,short slot,string location,string data)
{
 var x=new ItemsData{DataId=$"char_{actor}",Location=location,SlotId=slot,ItemId=type,ItemCount=count,ItemData=data};x.AutoId=db.InsertWithInt32Identity(x);return x;
}
var first=Item(238,100,0,"inventory","A");var second=Item(238,70,1,"inventory","B");var gold=Item(239,10,2,"inventory","C");var fast=Item(238,200,0,"fastSlots","D");
var scope=new[]{first,second,gold,fast};
var recipe=new Dictionary<short,int>{{238,120},{239,3}};var craft=new FurnitureCraftQuote{Furniture=q,Recipe=recipe};
Check(FurnitureCraftStore.TryPlan(craft,scope,out var plan)&&plan.Changes.Count==3&&plan.After.Single(x=>x.AutoId==second.AutoId).ItemCount==50&&plan.After.Single(x=>x.AutoId==gold.AutoId).ItemCount==7&&plan.After.Single(x=>x.AutoId==fast.AutoId).ItemCount==200,"exact inventory-only deterministic multi-material partial/whole plan");
recipe[238]=180;Check(!FurnitureCraftStore.TryPlan(craft,scope,out _),"counts in fast slots cannot satisfy craft");recipe[238]=120;
recipe[999]=1;Check(!FurnitureCraftStore.TryPlan(craft,scope,out _),"noncatalog material rejected");recipe.Remove(999);
recipe[238]=0;Check(!FurnitureCraftStore.TryPlan(craft,scope,out _),"zero recipe component rejected");recipe[238]=120;
Check(FurnitureTradeStore.Alias(" FURNITURE_1_0 ","furniture_1_0"),"exact storage alias normalization");
Guid op=Guid.NewGuid();
FurnitureCraftResult Buy()=>FurnitureCraftStore.Settle(db,craft,op,scope,10000,100,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==10000&&db.Characters.Single(x=>x.Uuid==actor).Earnedmoney==100&&db.Furniture.Single(x=>x.Uuid==house).Furniture=="{}"&&db.ItemsData.Single(x=>x.AutoId==first.AutoId).ItemCount==100&&db.ItemsData.Single(x=>x.AutoId==second.AutoId).ItemCount==70&&db.ItemsData.Single(x=>x.AutoId==gold.AutoId).ItemCount==10;
try{
 int alias=db.InsertWithInt32Identity(new ItemsData{DataId=$"CHAR_{actor}",Location="inventory",ItemId=238,ItemCount=1,SlotId=5,ItemData="A"});try{Check(Buy()==null&&Clean(),"aliased full char scope rejects craft");}finally{db.ItemsData.Where(x=>x.AutoId==alias).Delete();}
 db.ItemsData.Where(x=>x.AutoId==second.AutoId).Set(x=>x.ItemData,"changed").Update();Check(Buy()==null,"stale SQL material data rejects entire recipe");db.ItemsData.Where(x=>x.AutoId==second.AutoId).Set(x=>x.ItemData,"B").Update();
 int old=db.InsertWithInt32Identity(new ItemsData{DataId=FurnitureTradeStore.StorageOwner(house,0),Location="furniture",ItemId=19,ItemCount=1,SlotId=0,ItemData="test"});try{Check(Buy()==null&&Clean()&&db.ItemsData.Any(x=>x.AutoId==old),"reused storage nonempty never deleted");}finally{db.ItemsData.Where(x=>x.AutoId==old).Delete();}
 string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON furniture_craft_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
 try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back every material and furniture");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
 var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return FurnitureCraftStore.Settle(conn,craft,op,scope,10000,100,now);})));
 Check(race.Count(x=>x!=null)==1,"concurrent recipe exactly once");var result=race.Single(x=>x!=null);var r=result.Receipt;
 Check(!db.ItemsData.Any(x=>x.AutoId==first.AutoId)&&db.ItemsData.Single(x=>x.AutoId==second.AutoId).ItemCount==50&&db.ItemsData.Single(x=>x.AutoId==second.AutoId).ItemData=="B"&&db.ItemsData.Single(x=>x.AutoId==gold.AutoId).ItemCount==7&&db.ItemsData.Single(x=>x.AutoId==fast.AutoId).ItemCount==200&&db.Characters.Single(x=>x.Uuid==actor).Money==10000&&db.Characters.Single(x=>x.Uuid==actor).Earnedmoney==100&&db.Furniture.Single(x=>x.Uuid==house).Furniture==r.After,"exact consumed counts, untouched outside slots/wallet/earned, one furniture");
 q.Mode=2;q.Before=r.After;Check(FurnitureTradeStore.Settle(db,q,Guid.NewGuid(),10000,100,now)==null,"pending craft blocks cash resale");q.Mode=0;q.Before="{}";
 Check(Buy()==null,"replay denied");
 db.ItemsData.Where(x=>x.AutoId==second.AutoId).Set(x=>x.ItemCount,51).Update();Check(!FurnitureCraftStore.Reconcile(db,r),"divergent item scope denies startup ACK");db.ItemsData.Where(x=>x.AutoId==second.AutoId).Set(x=>x.ItemCount,50).Update();
 Check(FurnitureCraftStore.Reconcile(db,r)&&!FurnitureCraftStore.Reconcile(db,r),"exact startup reconciliation no regrant");
 q.Before=r.After;q.Id=1;q.Name="Шкаф с предметами";q.Model="hei_heist_bed_chestdrawer_04";recipe[238]=10;recipe[239]=1;
 var secondCraft=FurnitureCraftStore.Settle(db,craft,Guid.NewGuid(),result.Plan.After,10000,120,now);
 Check(secondCraft!=null&&db.Characters.Single(x=>x.Uuid==actor).Earnedmoney==100&&db.Characters.Single(x=>x.Uuid==actor).Money==10000&&FurnitureCraftStore.Reconcile(db,secondCraft.Receipt),"second legitimate recipe preserves unsaved runtime earned rather than writing it");
 Console.WriteLine($"{checks} furniture craft checks passed.");
}finally{db.GetTable<FurnitureCraftReceipt>().Where(x=>x.Actor==actor).Delete();db.ItemsData.Where(x=>x.DataId==$"char_{actor}").Delete();db.Furniture.Where(x=>x.Uuid==house).Delete();db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
