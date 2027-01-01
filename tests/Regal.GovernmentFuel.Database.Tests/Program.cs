using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var day=FuelBudgetStore.DayKey(new DateTime(2026,12,29));
var yesterday=FuelBudgetStore.DayKey(new DateTime(2026,12,28));
Check(day==20261229&&FuelBudgetStore.TryForDay(new FuelBudgetSnapshot(100,30,0),day,out var current)&&current.Left==30,"legacy day establishes baseline without topup");
Check(FuelBudgetStore.TryForDay(new FuelBudgetSnapshot(100,30,yesterday),day,out current)&&current.Left==100,"new day resets");
Check(!FuelBudgetStore.TryForDay(new FuelBudgetSnapshot(100,30,day),yesterday,out _),"backward day rejected");
Check(GovernmentStationFuelStore.TryQuote(20,100,5,39,out int liters,out int total)&&liters==7&&total==35,"dollar budget converted to whole liters");
Check(!GovernmentStationFuelStore.TryQuote(20,100,5,4,out _,out _)&&!GovernmentStationFuelStore.TryQuote(20,100,int.MaxValue,4,out _,out _),"zero affordable liters rejected");
var state=new FuelBudgetState();var start=new FuelBudgetSnapshot(100,30,0);
Check(state.Initialize(start)&&state.IsQuiet&&!state.Initialize(start),"budget initializes once");
using(var lease=state.TryAcquire()){Check(lease!=null&&!state.IsQuiet&&lease.Current==start&&!lease.PublishCommitted(new FuelBudgetSnapshot(100,31,0),start),"exact lease baseline");Check(lease.PublishCommitted(start,new FuelBudgetSnapshot(100,30,day)),"confirmed lease publication");}
using(var lease=state.TryAcquire()){lease.Freeze();}
Check(state.Frozen&&!state.IsQuiet&&state.TryAcquire()==null,"uncertain budget freezes");
var mayorQuote=new FuelAuthoritySnapshot{Uuid=1,Login="mayor",Name="Mayor_Test",FractionId=6,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",Lock="[]",RankAccess="{\"1\":[],\"2\":[]}",Departments="{}",Joined=new DateTime(2026,1,1)};
var intentStore=new FuelLimitIntentStore();var actor=new object();var account=new object();var character=new object();var session=new object();var member=new object();var faction=new object();var target=new object();var nowToken=new DateTime(2026,12,29);
var expectedBudget=new FuelBudgetSnapshot(100,30,day);
var offer=intentStore.Issue(mayorQuote,7,expectedBudget,actor,account,character,session,member,faction,target,nowToken);
Check(offer!=null&&intentStore.Take(1,offer.Token,actor,account,character,new object(),nowToken)==null&&intentStore.Take(1,Guid.NewGuid(),actor,account,character,session,nowToken)==null,"mayor draft binds actor and rejects wrong token");
Check(offer.Matches(mayorQuote,expectedBudget,actor,account,character,session,member,faction,target,nowToken)&&!offer.Matches(mayorQuote,expectedBudget,actor,account,character,session,new object(),faction,target,nowToken)&&!offer.Matches(mayorQuote,expectedBudget,actor,account,character,session,member,faction,new object(),nowToken),"exact authority member and target");
mayorQuote.Rank=1;Check(!offer.Matches(mayorQuote,expectedBudget,actor,account,character,session,member,faction,target,nowToken)&&intentStore.Issue(mayorQuote,7,expectedBudget,actor,account,character,session,member,faction,target,nowToken)==null,"rank revocation invalidates draft");mayorQuote.Rank=2;
Check(!offer.Matches(mayorQuote,new FuelBudgetSnapshot(100,29,day),actor,account,character,session,member,faction,target,nowToken),"budget changed cannot use old draft");
var replacement=intentStore.Issue(mayorQuote,7,expectedBudget,actor,account,character,session,member,faction,target,nowToken);
Check(replacement!=null&&intentStore.Take(1,offer.Token,actor,account,character,session,nowToken)==null&&intentStore.Take(1,replacement.Token,actor,account,character,session,nowToken)==replacement&&intentStore.Take(1,replacement.Token,actor,account,character,session,nowToken)==null,"replacement and exact one-use draft");
offer=intentStore.Issue(mayorQuote,7,expectedBudget,actor,account,character,session,member,faction,target,nowToken);
Check(intentStore.Take(1,offer.Token,actor,account,character,session,nowToken.AddMinutes(2))==null,"mayor draft expires");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
Check(FinanceLedgerStore.ConfigureCapture(db),"finance capture available on fresh schema");
string tag="GF"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
var now=DateTime.Now;
int Actor(string last,int money)
{
    db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,@last,@cash,'','[]',0)",new DataParameter("first",tag),new DataParameter("last",last),new DataParameter("cash",money));
    return db.Execute<int>("SELECT LAST_INSERT_ID()");
}
int buyer=Actor("Buyer",2),ownerId=Actor("Owner",100);
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=buyer,Character2=-1,Character3=-2,Characters=$"[{buyer},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=200}),shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
db.Characters.Where(c=>c.Uuid==ownerId).Set(c=>c.Bank,bank).Update();
int biz=Random.Shared.Next(2000000,20000000);
const string stock="[{\"Price\":5,\"Lefts\":80,\"Name\":\"Бензин\",\"Ordered\":false}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=1,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
string plate=("GF"+tag[^6..]).ToUpperInvariant();
const int issuer=18;
string ranks="{\"1\":[],\"2\":[]}",empty="[]",deps="{}";
var oldFractions=db.Fractions.Where(f=>f.Id==6||f.Id==issuer).ToArray();
var oldRanks=db.Fractionranks.Where(r=>r.Fraction==6||r.Fraction==issuer).ToArray();
var oldDays=db.GetTable<FuelBudgetDayRow>().Where(r=>r.FractionId==6||r.FractionId==issuer).ToArray();
db.Fractionranks.Where(r=>r.Fraction==6||r.Fraction==issuer).Delete();
foreach(int id in new[]{6,issuer})
{
    db.Fractions.Where(f=>f.Id==id).Set(f=>f.Departments,deps).Set(f=>f.Fuellimit,100).Set(f=>f.Fuelleft,39).Update();
    db.GetTable<FuelBudgetDayRow>().Where(r=>r.FractionId==id).Set(r=>r.DayKey,day).Update();
    db.Insert(new Fractionranks{Fraction=id,Rank=1,Name="Member",Access=empty});db.Insert(new Fractionranks{Fraction=id,Rank=2,Name="Leader",Access=empty});
}
db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,-10).Update();
db.Insert(new Fracranks{Uuid=buyer,Name=buyerName,Id=issuer,Rank=1,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
db.Insert(new Fractionvehicles{Fraction=issuer,Number=plate,Model="POLICE",Position="{}",Rotation="{}",Rank=1,Defaultrank=1,Components="{}"});
var a=new FuelAuthoritySnapshot{Uuid=buyer,Login=login,Name=buyerName,FractionId=issuer,Rank=1,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now};
var q=new StationFuelSnapshot{Buyer=buyer,BuyerLogin=login,BuyerName=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,UnitPrice=5,Stock=80,Target=MechanicTargetKind.Native,Plate=plate,Model="123",Fuel=20,MaxFuel=100};
var budget=new FuelBudgetSnapshot(100,39,day);
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash()=>db.Characters.Single(c=>c.Uuid==buyer).Money.Value;
int Profit()=>db.Money.Single(m=>m.Id==bank).Balance;
int Treasury()=>db.Fractions.Single(f=>f.Id==6).Money;
string Products()=>db.Businesses.Single(b=>b.Id==biz).Products;
int History()=>db.Businesshistory.Count(h=>h.Bizid==biz);
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor IN (@b,@o)",new DataParameter("b",buyer),new DataParameter("o",ownerId));
bool Unchanged()=>Events()==0&&Cash()==2&&Profit()==200&&Treasury()==-10&&FuelBudgetStore.Read(db,issuer)==budget&&Products()==stock&&History()==0&&!db.GetTable<GovernmentStationFuelReceipt>().Any(r=>r.Operation==token);
GovernmentStationFuelResult Buy(FuelBudgetSnapshot? expected=null,int baseline=-10,int treasury=-8,int money=2,string products=null,int balance=200,Guid? operation=null,int profitBank=-1,string model="police",int rank=1)=>
    GovernmentStationFuelStore.Buy(db,q,a,operation??op,money,products??stock,profitBank==-1?bank:profitBank,balance,model,rank,expected??budget,day,baseline,treasury,now,out _,FinanceLedgerStore.AppendTreasuryShop);
try
{
    Check(FuelBudgetStore.ValidAuthority(a)&&FuelBudgetStore.SameAuthority(a,a)&&Unchanged(),"sheriff actual fixture");
    Check(Buy(money:3)==null&&Buy(balance:201)==null&&Buy(model:"adder")==null&&Buy(rank:2)==null&&Buy(baseline:0)==null&&Buy(treasury:int.MinValue)==null&&Unchanged(),"cash/bank/fleet/treasury mismatches reject atomically");
    Check(Buy(expected:new FuelBudgetSnapshot(100,38,day))==null&&Unchanged(),"stale budget rejected");
    db.Fracranks.Where(r=>r.Uuid==buyer).Set(r=>r.Rank,2).Update();Check(Buy()==null&&Unchanged(),"stale membership rank rejected");db.Fracranks.Where(r=>r.Uuid==buyer).Set(r=>r.Rank,1).Update();
    Check(FuelBudgetStore.ChangeLimit(db,a,issuer,budget,day,200,out _)==FuelBudgetStatus.Rejected&&Unchanged(),"nonmayor cannot change quota");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON government_station_fuel_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fuel receipt failure'; END IF; END");
    try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back quota treasury bank stock history");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={ownerId} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller event failure'; END IF; END");
    try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"seller event failure rolls back treasury quota bank stock and history");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return GovernmentStationFuelStore.Buy(conn,q,a,op,2,stock,bank,200,"police",1,budget,day,-10,-8,now,out _,FinanceLedgerStore.AppendTreasuryShop);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var paid=race.Single(r=>r!=null);
    Check(paid.Receipt.Liters==7&&paid.Price==35&&paid.Receipt.FuelAfter==27&&paid.Stock==73&&paid.Cash==2&&Cash()==2&&Profit()==235&&Treasury()==-43&&History()==1&&FuelBudgetStore.Read(db,issuer)==new FuelBudgetSnapshot(100,4,day),"one exact cash-free settlement with signed treasury and pending deltas");
    int receiptId=db.Businesshistory.Single(h=>h.Bizid==biz).Autoid;
    Check(Events()==1&&db.Execute<int>("SELECT delta FROM regal_finance_events WHERE actor=@o AND source='treasury-shop' AND operation_id=@r",new DataParameter("o",ownerId),new DataParameter("r",receiptId.ToString(System.Globalization.CultureInfo.InvariantCulture)))==35,"one owner-only inflow, no officer expense");
    Check(Buy()==null&&Events()==1,"replay cannot duplicate finance event");
    Check(GovernmentStationFuelStore.HasPending(db,buyer,plate)&&GovernmentStationFuelStore.HasPending(db,ownerId,plate),"pending actor and fleet");
    q.Fuel=27;q.Stock=73;
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Money,100).Update();
    Check(StationFuelStore.Buy(db,q,Guid.NewGuid(),100,paid.Products,bank,235,1,now)==null&&Cash()==100,"normal path cannot clear pending government receipt");
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Money,2).Update();
    paid.Receipt.Liters++;Check(!GovernmentStationFuelStore.MarkPublished(db,paid.Receipt),"wrong ack rejected");paid.Receipt.Liters--;
    Check(GovernmentStationFuelStore.MarkPublished(db,paid.Receipt)&&!GovernmentStationFuelStore.MarkPublished(db,paid.Receipt),"ack once");
    Check(Buy(expected:paid.BudgetAfter,baseline:-43,treasury:-43,money:2,products:paid.Products,balance:235,operation:Guid.NewGuid())==null,"sub-liter quota cannot refill");
    Check(FuelBudgetStore.EnsureDay(db,issuer,paid.BudgetAfter,day,out var unchanged)==FuelBudgetStatus.Applied&&unchanged.Left==4,"same day cannot refresh quota");
    int tomorrow=FuelBudgetStore.DayKey(new DateTime(2026,12,30));
    Check(FuelBudgetStore.EnsureDay(db,issuer,paid.BudgetAfter,tomorrow,out var reset)==FuelBudgetStatus.Applied&&reset.Left==100,"new date resets exact once");
    Check(FuelBudgetStore.EnsureDay(db,issuer,paid.BudgetAfter,tomorrow,out _)==FuelBudgetStatus.ReloadRequired&&FuelBudgetStore.EnsureDay(db,issuer,reset,day,out _)==FuelBudgetStatus.Rejected,"stale and backwards date rejected");
    db.Fracranks.Where(r=>r.Uuid==buyer).Set(r=>r.Id,6).Set(r=>r.Rank,1).Update();a.FractionId=6;
    Check(FuelBudgetStore.ChangeLimit(db,a,issuer,reset,tomorrow,90,out _)==FuelBudgetStatus.Rejected,"CITY ordinary member denied");
    db.Fracranks.Where(r=>r.Uuid==buyer).Set(r=>r.Rank,2).Update();a.Rank=2;
    Check(FuelBudgetStore.ChangeLimit(db,a,issuer,reset,tomorrow,90,out var lowered)==FuelBudgetStatus.Applied&&lowered.Limit==90&&lowered.Left==90,"mayor lowering caps remaining dollars");
    Check(FuelBudgetStore.ChangeLimit(db,a,issuer,lowered,tomorrow,200,out var raised)==FuelBudgetStatus.Applied&&raised.Left==90&&raised.Limit==200,"mayor raising limit doesn't mint same-day allowance");
    db.Fracranks.Where(r=>r.Uuid==buyer).Set(r=>r.Id,issuer).Set(r=>r.Rank,1).Update();a.FractionId=issuer;a.Rank=1;
    db.Businesses.Where(b=>b.Id==biz).Set(b=>b.Owner,"Государство").Update();q.Owner="Государство";
    Check(GovernmentStationFuelStore.Buy(db,q,a,Guid.NewGuid(),2,paid.Products,0,0,"police",1,lowered,tomorrow,-43,-43,now,out bool reload)==null&&reload,"stale quota explicitly requires reload");
    Check(GovernmentStationFuelStore.Buy(db,q,a,Guid.NewGuid(),2,paid.Products,0,0,"police",1,raised,tomorrow,-42,-43,now,out reload)==null&&reload,"stale treasury explicitly requires reload");
    var statePaid=GovernmentStationFuelStore.Buy(db,q,a,Guid.NewGuid(),2,paid.Products,0,0,"police",1,raised,tomorrow,-43,-43,now,out reload,FinanceLedgerStore.AppendTreasuryShop);
    Check(statePaid!=null&&!reload&&statePaid.Receipt.Liters==18&&statePaid.Price==90&&statePaid.Stock==55&&Cash()==2&&Profit()==235&&Treasury()==-133&&statePaid.BudgetAfter.Left==0,"government-owned station takes exact treasury price without private-bank profit");
    Check(Events()==1,"state-owned station has no personal finance event");
    Check(GovernmentStationFuelStore.MarkPublished(db,statePaid.Receipt),"government-owned receipt acknowledged");

}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");
    db.Execute("DELETE FROM regal_finance_events WHERE actor IN (@b,@o)",new DataParameter("b",buyer),new DataParameter("o",ownerId));
    db.GetTable<GovernmentStationFuelReceipt>().Where(r=>r.Buyer==buyer).Delete();
    db.Fractionvehicles.Where(v=>v.Number==plate).Delete();db.Fracranks.Where(r=>r.Uuid==buyer).Delete();
    db.Fractionranks.Where(r=>r.Fraction==6||r.Fraction==issuer).Delete();foreach(var r in oldRanks)db.Insert(r);
    foreach(var f in oldFractions)db.Fractions.Where(r=>r.Id==f.Id).Set(r=>r.Money,f.Money).Set(r=>r.Fuellimit,f.Fuellimit).Set(r=>r.Fuelleft,f.Fuelleft).Set(r=>r.Departments,f.Departments).Update();
    foreach(var d in oldDays)db.GetTable<FuelBudgetDayRow>().Where(r=>r.FractionId==d.FractionId).Set(r=>r.DayKey,d.DayKey).Update();
    db.Businesshistory.Where(h=>h.Bizid==biz).Delete();db.Businesses.Where(b=>b.Id==biz).Delete();
    db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==buyer||c.Uuid==ownerId).Delete();db.Money.Where(m=>m.Id==bank||m.Id==shopBank).Delete();
}
Console.WriteLine($"{checks} government fuel checks passed");
