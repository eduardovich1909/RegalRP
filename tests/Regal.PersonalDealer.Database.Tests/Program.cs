using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(PersonalDealerQuote.ValidType(2)&&PersonalDealerQuote.ValidType(15)&&!PersonalDealerQuote.ValidType(1)&&!PersonalDealerQuote.ValidType(6),"exact showroom business types");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");Check(FinanceLedgerStore.ConfigureCapture(db),"finance migration ready");var now=DateTime.Now;string tag="PD"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",owner=tag+"_Owner",number="Z"+Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int selfBank=0;
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=500}),biz=10000000+Random.Shared.Next(1000000),bizBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns,bank) VALUES (@first,'Owner',1000,'','[]',0,0,0,@bank)",new DataParameter("first",tag),new DataParameter("bank",bank));
int seller=db.Execute<int>("SELECT LAST_INSERT_ID()");
string Products(int stock)=>"[{\"Name\":\"adder\",\"Price\":200,\"Lefts\":"+stock+"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=2,Money=bizBank,Products=Products(2),Enterpoint="{}",Unloadpoint="{}",Orders="[]"});
var d=new PersonalDealerQuote{BizId=biz,BizType=2,BizBank=bizBank,Owner=owner,ProductIndex=0,Stock=2,Products=Products(2),ProfitBank=bank,ProfitBalance=500};
var q=new PersonalShowroomQuote{Actor=actor,Login=login,Name=name,Route=1,Cash=1000,Rb=100,Price=200,Number=number,Model="adder",Components="{}",Air=false,AirModels=new[]{"akula"},Fleet=Array.Empty<PersonalShowroomAsset>(),InventorySlots=100,Inventory=Array.Empty<ItemsData>(),WarehouseReserved=Array.Empty<int>(),Dealer=d};
string inventory="char_"+actor,fault=tag+"_fail";var op=Guid.NewGuid();
PersonalDealerReceipt Buy()=>PersonalShowroomStore.Buy(db,q,op,now,FinanceLedgerStore.AppendShowroom) as PersonalDealerReceipt;
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor IN (@b,@s)",new DataParameter("b",actor),new DataParameter("s",seller));
int Delta(int id)=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE actor=@a AND source='vehicle-dealer'",new DataParameter("a",id));
bool Clean()=>Events()==0&&db.Characters.Single(x=>x.Uuid==actor).Money==1000&&db.Money.Single(x=>x.Id==bank).Balance==500&&db.Businesses.Single(x=>x.Id==biz).Products==Products(2)&&!db.Businesshistory.Any(x=>x.Bizid==biz)&&!db.Vehicles.Any(x=>x.Holder==name)&&!db.ItemsData.Any(x=>x.DataId==inventory)&&!db.GetTable<PersonalDealerReceipt>().Any(x=>x.Actor==actor);
try{
Check(PersonalShowroomStore.Valid(q)&&Clean(),"owned dealer fixture");
d.Stock--;Check(Buy()==null&&Clean(),"stale exact stock");d.Stock++;
d.ProfitBalance--;Check(Buy()==null&&Clean(),"stale owner bank");d.ProfitBalance++;
d.Owner+="x";Check(Buy()==null&&Clean(),"stale owner");d.Owner=owner;
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON personal_dealer_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back vehicle, key, buyer debit, stock, owner bank and history");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={seller} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='finance failure'; END IF; END");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"second event failure rolls back vehicle, key, stock, owner bank, buyer cash, history, receipt and first event");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return PersonalShowroomStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now,FinanceLedgerStore.AppendShowroom) as PersonalDealerReceipt;})).ToArray();start.Set();var results=await Task.WhenAll(tasks);Check(results.Count(x=>x!=null)==1,"concurrent owned dealer purchase once");
var r=results.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==800&&db.Money.Single(x=>x.Id==bank).Balance==700&&db.Businesses.Single(x=>x.Id==biz).Products==r.ProductsAfter&&r.StockAfter==1&&r.HistoryId>0&&db.Businesshistory.Single(x=>x.Bizid==biz).Autoid==r.HistoryId&&db.ItemsData.Single(x=>x.AutoId==r.KeyId).ItemData==r.VehicleId+"_0","owned dealer exact asset/key/debit, profit stock and history");
Check(Events()==2&&Delta(actor)==-200&&Delta(seller)==200,"owned dealer exact buyer and owner movement once");
Check(PersonalShowroomStore.HasPending(db,actor,login)&&Buy()==null,"pending and replay denied");r.HistoryId++;Check(!PersonalShowroomStore.MarkPublished(db,r),"tampered dealer receipt");r.HistoryId--;
db.Money.Where(x=>x.Id==bank).Set(x=>x.Balance,701).Update();Check(!PersonalShowroomStore.Reconcile(db,r),"startup divergent owner bank denies ACK");db.Money.Where(x=>x.Id==bank).Set(x=>x.Balance,700).Update();
db.Businesshistory.Where(x=>x.Autoid==r.HistoryId).Set(x=>x.Price,201).Update();Check(!PersonalShowroomStore.Reconcile(db,r),"startup divergent exact history denies ACK");db.Businesshistory.Where(x=>x.Autoid==r.HistoryId).Set(x=>x.Price,200).Update();
db.Characters.Where(x=>x.Firstname==tag&&x.Lastname=="Owner").Set(x=>x.Bank,0).Update();Check(!PersonalShowroomStore.Reconcile(db,r),"startup owner bank membership lost denies ACK");db.Characters.Where(x=>x.Firstname==tag&&x.Lastname=="Owner").Set(x=>x.Bank,bank).Update();
Check(PersonalShowroomStore.Reconcile(db,r),"exact owned dealer recovery");
Check(Events()==2&&Delta(actor)==-200&&Delta(seller)==200,"receipt replay and recovery add no events");
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Inventory=db.ItemsData.Where(x=>x.DataId==inventory&&x.Location=="inventory").ToArray();q.Cash=800;q.Number="Y"+number[1..];op=Guid.NewGuid();
d.BizType=15;d.Stock=0;d.Products=Products(0);d.ProfitBank=0;d.ProfitBalance=0;db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,15).Set(x=>x.Products,d.Products).Update();
r=Buy();Check(r!=null&&r.HistoryId==0&&r.StockAfter==0&&db.Money.Single(x=>x.Id==bank).Balance==700&&db.Businesshistory.Count(x=>x.Bizid==biz)==1&&db.Characters.Single(x=>x.Uuid==actor).Money==600&&PersonalShowroomStore.Reconcile(db,r),"type15 zero stock retains bypass, no extra profit or history");
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Inventory=db.ItemsData.Where(x=>x.DataId==inventory&&x.Location=="inventory").ToArray();q.Cash=600;q.Number="X"+number[1..];op=Guid.NewGuid();
d.Owner="Государство";d.BizType=2;d.Stock=2;d.Products=Products(2);db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,2).Set(x=>x.Owner,d.Owner).Set(x=>x.Products,d.Products).Update();
r=Buy();Check(r!=null&&r.HistoryId==0&&r.StockAfter==2&&db.Money.Single(x=>x.Id==bank).Balance==700&&db.Businesshistory.Count(x=>x.Bizid==biz)==1&&db.Characters.Single(x=>x.Uuid==actor).Money==400&&PersonalShowroomStore.Reconcile(db,r),"government dealer no stock/profit/history but exact personal debit and asset");
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Inventory=db.ItemsData.Where(x=>x.DataId==inventory&&x.Location=="inventory").ToArray();q.Cash=400;q.Number="W"+number[1..];op=Guid.NewGuid();
d.Owner=owner;d.BizType=15;d.Stock=1;d.Products=Products(1);d.ProfitBank=bank;d.ProfitBalance=700;db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,15).Set(x=>x.Owner,owner).Set(x=>x.Products,d.Products).Update();
r=Buy();Check(r!=null&&r.HistoryId>0&&r.StockAfter==0&&db.Money.Single(x=>x.Id==bank).Balance==900&&db.Businesshistory.Count(x=>x.Bizid==biz)==2&&db.Characters.Single(x=>x.Uuid==actor).Money==200&&PersonalShowroomStore.Reconcile(db,r),"type15 positive stock retains ordinary profit/history");
q.Fleet=PersonalShowroomStore.ReadFleet(db,name);q.Inventory=db.ItemsData.Where(x=>x.DataId==inventory&&x.Location=="inventory").ToArray();q.Cash=200;q.Number="V"+number[1..];op=Guid.NewGuid();
d.BizType=2;d.Stock=0;d.Products=Products(0);d.ProfitBalance=900;db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,2).Set(x=>x.Products,d.Products).Update();
Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==200&&db.Money.Single(x=>x.Id==bank).Balance==900,"ordinary owned dealer empty stock still denies purchase");
Check(Events()==6&&Delta(actor)==-800&&Delta(seller)==400,"bypass and government debit buyer only; owned dealer owner revenue exact");
selfBank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=name,Balance=0});
db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Bank,selfBank).Update();
d.Owner=name;d.Stock=1;d.Products=Products(1);d.ProfitBank=selfBank;d.ProfitBalance=0;
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Owner,name).Set(x=>x.Products,d.Products).Update();
r=Buy();Check(r!=null&&db.Characters.Single(x=>x.Uuid==actor).Money==0&&db.Money.Single(x=>x.Id==selfBank).Balance==200&&Events()==6&&PersonalShowroomStore.Reconcile(db,r),"own dealer purchase converts wallet to own bank without external event");
Console.WriteLine($"{checks} personal dealer checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<PersonalDealerReceipt>().Where(x=>x.Actor==actor).Delete();db.Execute("DELETE FROM regal_finance_events WHERE actor IN (@b,@s)",new DataParameter("b",actor),new DataParameter("s",seller));db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.ItemsData.Where(x=>x.DataId==inventory||x.DataId=="warehouse_"+actor).Delete();db.Vehicles.Where(x=>x.Holder==name).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor||x.Firstname==tag&&x.Lastname=="Owner").Delete();db.Money.Where(x=>x.Id==bank||x.Id==bizBank||selfBank>0&&x.Id==selfBank).Delete();}
