using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(StateBusinessPurchaseStore.TryReserve(125000,0.026,out int reserve)&&reserve==64&&StateBusinessPurchaseStore.TryReserve(0,0.026,out reserve)&&reserve==0&&!StateBusinessPurchaseStore.TryReserve(int.MaxValue,100,out _),"original float tax and banker rounding, checked overflow and explicit zero");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");Check(FinanceLedgerStore.ConfigureCapture(db),"finance migration ready");var now=DateTime.Now;string tag="SB"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",gov="Государство";
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',300000,'','[]',0,0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Redbucks=100,Viplvl=0,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int bank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=50}),biz=10000000+Random.Shared.Next(1000000);
string products="[{\"Name\":\"a\",\"Price\":10,\"Lefts\":2,\"Autosell\":1,\"Ordered\":true},{\"Name\":\"b\",\"Price\":20,\"Lefts\":3}]",orders="[{\"Name\":\"a\",\"Amount\":3},{\"Name\":\"b\",\"Amount\":5}]";
db.Insert(new Businesses{Id=biz,Owner=gov,Type=2,Money=bank,Sellprice=125000,Products=products,Enterpoint="{}",Unloadpoint="{}",Orders=orders,Mafia=-1,Tax=0.026});
var q=new StateBusinessPurchaseQuote{Actor=actor,Login=login,Name=name,Vip=0,Admin=0,Server=1,BizId=biz,Type=2,Price=125000,Cash=300000,BankId=bank,BankHolder="",ReserveBefore=50,Tax=0.026,Mafia=-1,Products=products,Orders=orders,Owned="[]",TakenIndices=new[]{1}};
var op=Guid.NewGuid();string fault=tag+"_fail";
StateBusinessPurchaseReceipt Buy()=>StateBusinessPurchaseStore.Buy(db,q,op,now,FinanceLedgerStore.AppendStateBusiness);
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));
int Delta()=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE actor=@a AND source='state-business'",new DataParameter("a",actor));
bool Clean()=>Events()==0&&db.Characters.Single(x=>x.Uuid==actor).Money==300000&&db.Characters.Single(x=>x.Uuid==actor).Biz=="[]"&&db.Businesses.Single(x=>x.Id==biz).Owner==gov&&db.Businesses.Single(x=>x.Id==biz).Products==products&&db.Businesses.Single(x=>x.Id==biz).Orders==orders&&db.Money.Single(x=>x.Id==bank).Balance==50&&!db.GetTable<StateBusinessPurchaseReceipt>().Any(x=>x.Actor==actor);
try{
Check(StateBusinessPurchaseStore.Valid(q)&&Clean(),"exact government business fixture");
Check(StateBusinessPurchaseStore.TryReset("[{\"Name\":\"a\",\"Price\":1,\"Lefts\":2},{\"Name\":\"a\",\"Price\":1,\"Lefts\":4}]",orders,new[]{1},out string duplicateReset,out _)&&duplicateReset.Contains("\"Lefts\":0"),"reset preserves separate same-name legacy product rows");
q.TakenIndices=new[]{1,1};Check(!StateBusinessPurchaseStore.Valid(q),"duplicate retained order index rejected");q.TakenIndices=new[]{1};
db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Adminlvl,1).Update();Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==300000,"stale persisted administrator level");db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Adminlvl,0).Update();
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Owner,name+"_other").Update();Check(Buy()==null&&db.Characters.Single(x=>x.Uuid==actor).Money==300000,"stale government ownership");db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Owner,gov).Update();
db.Insert(new Businesses{Id=biz+2,Owner=gov,Type=2,Money=bank,Sellprice=1,Products="[]",Enterpoint="{}",Unloadpoint="{}",Orders="[]",Mafia=-1,Tax=0.026});
try{Check(Buy()==null&&Clean(),"shared reserve bank denied");}finally{db.Businesses.Where(x=>x.Id==biz+2).Delete();}
var pending=new PersonalDealerReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor+1000000,Login=tag+"pending",Name=tag+"_Pending",Route=1,Price=1,CashBefore=1,CashAfter=0,RbBefore=0,RbAfter=0,VehicleId=1,Number="PENDING",Model="adder",Components="{}",KeyId=1,KeyLocation="inventory",KeySlot=0,GarageId=-1,GarageBase=-1,GarageUpgrade=-1,GarageSlot=-1,Created=now,BizId=biz,BizType=2,BizBank=bank,BizOwner=gov,ProductIndex=0,StockBefore=0,StockAfter=0,ProductsBefore="[]",ProductsAfter="[]",ProfitBank=0,ProfitBefore=0,ProfitAfter=0,HistoryId=0};
db.Insert(pending);try{Check(Buy()==null&&Clean(),"pending dealer receipt on same business denies acquisition");}finally{db.GetTable<PersonalDealerReceipt>().Where(x=>x.Operation==pending.Operation).Delete();}
q.Admin=1;Check(Buy()==null&&Clean(),"original production administrator restriction");q.Admin=0;
q.Vip=1;Check(Buy()==null&&Clean(),"stale persisted VIP cap tier");q.Vip=0;
q.Cash--;Check(Buy()==null&&Clean(),"stale wallet");q.Cash++;
q.ReserveBefore--;Check(Buy()==null&&Clean(),"stale reserve");q.ReserveBefore++;
q.Orders="[]";Check(Buy()==null&&Clean(),"stale orders");q.Orders=orders;
q.Products="[]";Check(Buy()==null&&Clean(),"stale products");q.Products=products;
var auction=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=biz+1,Time=now,CreateUUID=actor+1,LastBetUUID=actor+2,Title="",Text="",Image="",CreatePrice=100,LastPrice=100,BetCount=2,BetsData=$"[{{\"UUID\":{actor},\"Bet\":10}}]",EscrowHolder=gov,IsEnd=false});
try{Check(Buy()==null&&Clean(),"prior active business auction bid blocks ownership");}finally{db.Auctions.Where(x=>x.AutoId==auction).Delete();}
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON state_business_purchase_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back ownership, wallet, membership, stock orders and reserve");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='finance failure'; END IF; END");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"finance failure rolls back cash, owner, stock, orders, membership, reserve and receipt");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
using var start=new ManualResetEventSlim();var tasks=Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return StateBusinessPurchaseStore.Buy(conn,q,i==0?op:Guid.NewGuid(),now,FinanceLedgerStore.AppendStateBusiness);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);Check(results.Count(x=>x!=null)==1,"concurrent state business acquisition once");
var r=results.Single(x=>x!=null);var b=db.Businesses.Single(x=>x.Id==biz);
Check(b.Owner==name&&b.Products==r.ProductsAfter&&b.Orders==r.OrdersAfter&&r.OrdersAfter=="[{\"Name\":\"b\",\"Amount\":5}]"&&r.ProductsAfter.Contains("\"Lefts\":0")&&
 db.Characters.Single(x=>x.Uuid==actor).Money==175000&&db.Characters.Single(x=>x.Uuid==actor).Biz=="["+biz+"]"&&db.Money.Single(x=>x.Id==bank).Balance==64,"exact debit, ownership, zero stock, retained taken orders, original server-funded reserve");
Check(Events()==1&&Delta()==-125000,"actual purchase cash expense, server funded reserve not personal income");
Check(StateBusinessPurchaseStore.HasPending(db,actor,biz)&&Buy()==null,"pending and replay denied");
db.Money.Where(x=>x.Id==bank).Set(x=>x.Balance,65).Update();Check(!StateBusinessPurchaseStore.Reconcile(db,r),"startup reserve divergence denies ACK");db.Money.Where(x=>x.Id==bank).Set(x=>x.Balance,64).Update();
Check(StateBusinessPurchaseStore.Reconcile(db,r)&&!StateBusinessPurchaseStore.Reconcile(db,r),"startup exact proof once");
Check(Events()==1&&Delta()==-125000,"replay and startup ACK do not duplicate expense");
// Set up a second independent acquisition in this disposable fixture.
db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Biz,"[]").Update();
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Owner,gov).Set(x=>x.Sellprice,0).Update();
q.Owned="[]";q.Cash=175000;q.Price=0;q.ReserveBefore=64;q.Products=r.ProductsAfter;q.Orders=r.OrdersAfter;q.TakenIndices=Array.Empty<int>();op=Guid.NewGuid();
r=Buy();Check(r!=null&&r.CashAfter==175000&&db.Businesses.Single(x=>x.Id==biz).Owner==name&&db.Money.Single(x=>x.Id==bank).Balance==0&&Events()==1&&StateBusinessPurchaseStore.Reconcile(db,r),"zero-price acquisition creates no personal finance event");
Console.WriteLine($"{checks} state business acquisition checks passed.");
}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<StateBusinessPurchaseReceipt>().Where(x=>x.Actor==actor).Delete();db.Execute("DELETE FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
