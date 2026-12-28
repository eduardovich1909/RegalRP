using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(StationFuelStore.TryQuote(20,100,9999,5,out int liters,out int total)&&liters==80&&total==400,"full tank exact arithmetic");
Check(StationFuelStore.TryQuote(20,100,15,5,out liters,out total)&&liters==15&&total==75,"partial exact arithmetic");
Check(!StationFuelStore.TryQuote(0,500,99999,5,out _,out _)&&!StationFuelStore.TryQuote(0,500,int.MaxValue,5,out _,out _)&&!StationFuelStore.TryQuote(0,500,500,int.MaxValue,out _,out _),"gov sentinel and overflow rejected");
Check(!StationFuelStore.TryQuote(-1,100,1,1,out _,out _)&&!StationFuelStore.TryQuote(100,100,9999,1,out _,out _)&&!StationFuelStore.TryQuote(0,100,0,1,out _,out _)&&!StationFuelStore.TryQuote(0,100,1,0,out _,out _)&&!StationFuelStore.TryQuote(0,501,1,1,out _,out _),"invalid fuel, quantity, unit or capacity");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="SF"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
var now=DateTime.Now;
int Actor(string last,int money)
{
    db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,@last,@cash,'','[]',0)",new DataParameter("first",tag),new DataParameter("last",last),new DataParameter("cash",money));
    return db.Execute<int>("SELECT LAST_INSERT_ID()");
}
int buyer=Actor("Buyer",5000),ownerId=Actor("Owner",100);
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=buyer,Character2=-1,Character3=-2,Characters=$"[{buyer},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=200}),shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
db.Characters.Where(c=>c.Uuid==ownerId).Set(c=>c.Bank,bank).Update();
int biz=Random.Shared.Next(2000000,20000000);
const string stock="[{\"Price\":5,\"Lefts\":80,\"Name\":\"Бензин\",\"Ordered\":false},{\"Price\":8,\"Lefts\":7,\"Name\":\"Other\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=1,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
string plate=("SF"+tag[^6..]).ToUpperInvariant(),nativePlate=("SN"+tag[^6..]).ToUpperInvariant(),orgPlate=("SO"+tag[^6..]).ToUpperInvariant();
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=400,Fuel=45,Components="{}",Tag="",Keynum=4});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=ownerId,Name=tag+"Org",Ranks="{}",Departments="{}",Status=1});
db.Insert(new Orgvehicles{Organization=org,Number=orgPlate,Model="adder",Position=0,Rank=2,Components="{}",Petrol=50});
var q=new StationFuelSnapshot{Buyer=buyer,BuyerLogin=login,BuyerName=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,UnitPrice=5,Stock=80,Target=MechanicTargetKind.Personal,VehicleId=car,
    Plate=plate,Model="adder",VehicleOwner=owner,KeyNum=4,Fuel=20,MaxFuel=100};
Guid op=Guid.NewGuid();string tok=op.ToString("N"),fault=tag+"_fail";
int Cash()=>db.Characters.Single(c=>c.Uuid==buyer).Money.Value;
int Profit()=>db.Money.Single(m=>m.Id==bank).Balance;
int Fuel()=>db.Vehicles.Single(v=>v.AutoId==car).Fuel;
string Products()=>db.Businesses.Single(b=>b.Id==biz).Products;
int History()=>db.Businesshistory.Count(h=>h.Bizid==biz);
bool Unchanged()=>Cash()==5000&&Profit()==200&&Fuel()==45&&Products()==stock&&History()==0&&!db.GetTable<StationFuelReceipt>().Any(r=>r.Operation==tok);
StationFuelResult Buy(int cash=5000,int amount=10,string products=null,int balance=200,Guid? operation=null,int profitBank=-1)=>
    StationFuelStore.Buy(db,q,operation??op,cash,products??stock,profitBank==-1?bank:profitBank,balance,amount,now);
try
{
    Check(StationFuelStore.Valid(q)&&StationFuelStore.Same(q,q),"valid quote identity");
    Check(Buy(cash:4999)==null&&Buy(cash:49)==null&&Buy(amount:81)==null&&Buy(amount:99999)==null&&Buy(balance:201)==null&&Buy(profitBank:shopBank)==null&&Unchanged(),"stale wallet, bank, quantity and gov rejected atomically");
    q.BuyerName+="X";Check(Buy()==null&&Unchanged(),"stale buyer name");q.BuyerName=buyerName;
    q.VehicleOwner+="X";Check(Buy()==null&&Unchanged(),"stale vehicle holder");q.VehicleOwner=owner;
    q.KeyNum++;Check(Buy()==null&&Unchanged(),"stale vehicle key");q.KeyNum--;
    q.Owner+="X";Check(Buy()==null&&Unchanged(),"stale business owner");q.Owner=owner;
    q.UnitPrice++;Check(Buy()==null&&Unchanged(),"stale unit price");q.UnitPrice--;
    q.Stock--;Check(Buy()==null&&Unchanged(),"stale stock");q.Stock++;
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Demorgan,1).Update();Check(Buy()==null&&Unchanged(),"demorgan actor rejected");db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Demorgan,0).Update();
    var otherToken=Guid.NewGuid().ToString("N");
    db.Insert(new MechanicServiceReceipt{Operation=otherToken,Buyer=ownerId,Seller=buyer,Kind=2,Target=1,VehicleId=car,Plate=plate,Model="adder",Price=5,Liters=1,
        BuyerBefore=100,BuyerAfter=95,SellerBefore=100,SellerAfter=105,CargoBefore=1,CargoAfter=0,FuelBefore=20,FuelAfter=21,Published=false,Created=now});
    try{Check(Buy()==null&&Unchanged(),"pending mechanic receipt blocks station refill");}
    finally{db.GetTable<MechanicServiceReceipt>().Where(r=>r.Operation==otherToken).Delete();}
    db.Insert(new Orgvehicles{Organization=org,Number=plate,Model="adder",Position=1,Rank=0,Components="{}",Petrol=20});
    try{Check(Buy()==null&&Unchanged(),"personal/org plate alias collision rejected");}
    finally{db.Orgvehicles.Where(v=>v.Organization==org&&v.Number==plate).Delete();}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON station_fuel_receipts FOR EACH ROW BEGIN IF NEW.operation='{tok}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fuel receipt failure'; END IF; END");
    try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back cash stock bank history and fuel");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return StationFuelStore.Buy(conn,q,op,5000,stock,bank,200,10,now);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
    var paid=race.Single(r=>r!=null);
    Check(paid.Receipt.FuelBefore==20&&paid.Receipt.PersistedFuelBefore==45&&paid.Receipt.FuelAfter==30&&Fuel()==30&&Cash()==4950&&Profit()==250&&paid.Stock==70&&History()==1,"one exact personal fuel transaction; persisted fuel may legitimately lag live");
    Check(StationFuelStore.HasPending(db,buyer,MechanicTargetKind.Personal,car,0,plate)&&StationFuelStore.HasPending(db,ownerId,MechanicTargetKind.Personal,car,0,plate),"pending blocks both payer and asset");
    q.Fuel=30;q.Stock=70;
    Check(Buy(4950,10,paid.Products,250,Guid.NewGuid())==null,"pending prevents another payment");
    paid.Receipt.FuelAfter++;Check(!StationFuelStore.MarkPublished(db,paid.Receipt),"mismatched publication rejected");paid.Receipt.FuelAfter--;
    Check(StationFuelStore.MarkPublished(db,paid.Receipt)&&!StationFuelStore.MarkPublished(db,paid.Receipt)&&Buy(4950,10,paid.Products,250)==null,"acknowledgment exact and replay rejected");
    q.Target=MechanicTargetKind.Native;q.VehicleId=0;q.VehicleOwner=null;
    Check(Buy(4950,10,paid.Products,250,Guid.NewGuid())==null,"persistent personal plate cannot masquerade as native");
    q.Target=MechanicTargetKind.Organization;q.OrgId=org;q.OrgSlot=0;q.OrgRank=1;q.Plate=orgPlate;q.Fuel=40;
    Check(Buy(4950,10,paid.Products,250,Guid.NewGuid())==null,"stale organization rank");
    q.OrgRank=2;
    var orgFill=Buy(4950,10,paid.Products,250,Guid.NewGuid());
    Check(orgFill!=null&&orgFill.Receipt.PersistedFuelBefore==50&&db.Orgvehicles.Single(v=>v.Organization==org).Petrol==50&&Cash()==4900&&Profit()==300&&History()==2,"organization fuel exact row");
    Check(StationFuelStore.MarkPublished(db,orgFill.Receipt),"org publication acknowledgment");
    q.Target=MechanicTargetKind.Native;q.OrgId=0;q.Plate=nativePlate;q.Fuel=20;q.Stock=60;
    db.Businesses.Where(b=>b.Id==biz).Set(b=>b.Owner,"Государство").Update();q.Owner="Государство";
    var native=Buy(4900,10,orgFill.Products,0,Guid.NewGuid(),0);
    Check(native!=null&&native.Receipt.PersistedFuelBefore==-1&&Cash()==4850&&Profit()==300&&History()==3&&native.Stock==50,"government-owned station native fill has no private bank profit");
    Check(StationFuelStore.MarkPublished(db,native.Receipt),"native publication acknowledgment");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");
    db.GetTable<StationFuelReceipt>().Where(r=>r.Buyer==buyer).Delete();
    db.GetTable<MechanicServiceReceipt>().Where(r=>r.Buyer==ownerId&&r.Seller==buyer).Delete();
    db.Businesshistory.Where(h=>h.Bizid==biz).Delete();db.Businesses.Where(b=>b.Id==biz).Delete();
    db.Orgvehicles.Where(v=>v.Organization==org).Delete();db.Organizations.Where(o=>o.Organization==org).Delete();
    db.Vehicles.Where(v=>v.AutoId==car).Delete();db.Accounts.Where(a=>a.Login==login).Delete();
    db.Characters.Where(c=>c.Uuid==buyer||c.Uuid==ownerId).Delete();db.Money.Where(m=>m.Id==bank||m.Id==shopBank).Delete();
}
Console.WriteLine($"{checks} station fuel checks passed");
