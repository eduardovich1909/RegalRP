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
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=buyer,Character2=-1,Character3=-2,Characters=$"[{buyer},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=200}),shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
db.Characters.Where(c=>c.Uuid==ownerId).Set(c=>c.Bank,bank).Update();
int biz=Random.Shared.Next(2000000,20000000);
const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"Средство для мытья\",\"Ordered\":false},{\"Price\":8,\"Lefts\":7,\"Name\":\"Other\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=13,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
string plate=("SF"+tag[^6..]).ToUpperInvariant(),nativePlate=("SN"+tag[^6..]).ToUpperInvariant(),orgPlate=("SO"+tag[^6..]).ToUpperInvariant();
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=400,Fuel=45,Dirt=3.5f,Components="{\"Engine\":-1}",Tag="",Keynum=4});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=ownerId,Name=tag+"Org",Ranks="{}",Departments="{}",Status=1});
db.Insert(new Orgvehicles{Organization=org,Number=orgPlate,Model="adder",Position=0,Rank=2,Components="{}",Petrol=50,Dirt=2.5f});

Check(DirtRules.TryIncrease(2,2,3,-1,1000)&&!DirtRules.TryIncrease(2,2,1,-1,1000),"legitimate increase only, no client wash");
Check(!DirtRules.TryIncrease(0,2,3,-1,2000)&&!DirtRules.TryIncrease(2,2,float.NaN,-1,2000)&&!DirtRules.TryIncrease(2,2,16,-1,2000),"stale after wash and invalid range denied");
Check(!DirtRules.TryIncrease(3,2,4,1000,21000)&&!DirtRules.TryIncrease(3,3,3,1000,21000),"competing repeated report cannot reuse prior baseline or apply zero delta");
Check(!DirtRules.TryIncrease(2,2,8,-1,20000)&&!DirtRules.TryIncrease(2,2,3,1000,1100)&&DirtRules.TryIncrease(2,2,3,1000,21000),"bounded increase and actual report interval");
var q=new CarwashQuote{Buyer=buyer,Login=login,Name=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,Price=100,Stock=80,Target=MechanicTargetKind.Personal,VehicleId=car,VehicleOwner=owner,Plate=plate,Model="adder",KeyNum=4,Dirt=4,NativeKey=Guid.NewGuid().ToString("N")};
Guid op=Guid.NewGuid();CarwashResult Buy()=>CarwashStore.Buy(db,q,op,5000,stock,bank,200,now);
bool Clean()=>db.Characters.Single(c=>c.Uuid==buyer).Money==5000&&db.Money.Single(m=>m.Id==bank).Balance==200&&db.Vehicles.Single(v=>v.AutoId==car).Dirt==3.5f&&db.Businesses.Single(b=>b.Id==biz).Products==stock&&db.Businesshistory.Count(h=>h.Bizid==biz)==0;
try{
Check(CarwashStore.Valid(q),"dirty personal vehicle driven by nonowner is legitimate");
q.Dirt=0;Check(Buy()==null&&Clean(),"already clean no fee");q.Dirt=4;
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,12).Update();Check(Buy()==null&&Clean(),"wrong business type denied");db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,13).Update();
q.Price=1;Check(Buy()==null&&Clean(),"stale configured price denied");q.Price=100;
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON carwash_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"receipt rollback restores money, stock, history and dirt");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return CarwashStore.Buy(d,q,op,5000,stock,bank,200,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact purchase once");var result=race.Single(x=>x!=null);var r=result.Receipt;
Check(result.Cash==4900&&result.Bank==300&&result.Stock==79&&r.DirtBefore==4&&r.DbDirtBefore==3.5f&&db.Vehicles.Single(v=>v.AutoId==car).Dirt==0&&db.Businesshistory.Count(h=>h.Bizid==biz)==1,"exact personal dirt, cash, stock, bank and history");
Check(Buy()==null&&CarwashStore.HasPending(db,buyer,car,biz,plate,q.NativeKey)&&AdminClearVehicleStore.PendingGarageSlot(db,car),"pending/replay and exact asset blocked");
db.Businesshistory.Where(x=>x.Autoid==r.HistoryId).Set(x=>x.Price,99).Update();Check(!CarwashStore.VerifyCommitted(db,r),"divergent history denies recovery");db.Businesshistory.Where(x=>x.Autoid==r.HistoryId).Set(x=>x.Price,100).Update();
Check(CarwashStore.Reconcile(db,r)&&!CarwashStore.Reconcile(db,r),"exact personal no-replay ACK");
q.Target=MechanicTargetKind.Organization;q.VehicleId=0;q.VehicleOwner=null;q.KeyNum=0;q.OrgId=org;q.OrgSlot=0;q.OrgRank=2;q.Plate=orgPlate;q.Stock=79;q.Dirt=2.5f;q.NativeKey=Guid.NewGuid().ToString("N");
result=CarwashStore.Buy(db,q,Guid.NewGuid(),4900,result.Products,bank,300,now);
Check(result!=null&&result.Cash==4800&&db.Orgvehicles.Single(x=>x.Organization==org).Dirt==0&&CarwashStore.Reconcile(db,result.Receipt),"organization exact fleet washed without artificial rank gate");
q.Target=MechanicTargetKind.Native;q.OrgId=0;q.Plate=nativePlate;q.Model="1234";q.Stock=78;q.Dirt=3;q.NativeKey=Guid.NewGuid().ToString("N");
result=CarwashStore.Buy(db,q,Guid.NewGuid(),4800,result.Products,bank,400,now);
Check(result!=null&&result.Cash==4700&&CarwashStore.Reconcile(db,result.Receipt),"native vehicle exact receipt with no persisted asset mutation");
q.Stock=77;q.Plate=plate;q.NativeKey=Guid.NewGuid().ToString("N");
Check(CarwashStore.Buy(db,q,Guid.NewGuid(),4700,result.Products,bank,500,now)==null,"native plate cannot alias persistent asset");
q.Plate=nativePlate;q.Owner=CarwashStore.Government;q.NativeKey=Guid.NewGuid().ToString("N");
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Owner,CarwashStore.Government).Update();
result=CarwashStore.Buy(db,q,Guid.NewGuid(),4700,result.Products,0,0,now);
Check(result!=null&&result.Cash==4600&&result.Bank==0&&db.Money.Single(x=>x.Id==bank).Balance==500&&CarwashStore.Reconcile(db,result.Receipt),"government wash exact cash sink and no private profit");
string free=result.Products.Replace("\"Price\":100","\"Price\":0");db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Products,free).Update();
q.Stock=76;q.Price=0;q.NativeKey=Guid.NewGuid().ToString("N");q.Plate="";
result=CarwashStore.Buy(db,q,Guid.NewGuid(),4600,free,0,0,now);
Check(result!=null&&result.Cash==4600&&result.Stock==75&&CarwashStore.Reconcile(db,result.Receipt),"actual configured zero price and blank native plate retain legitimate stock use");
Console.WriteLine($"{checks} carwash database checks passed.");
}finally{db.GetTable<CarwashReceipt>().Where(x=>x.Buyer==buyer).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Orgvehicles.Where(x=>x.Organization==org).Delete();db.Organizations.Where(x=>x.Organization==org).Delete();db.Vehicles.Where(x=>x.AutoId==car).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
