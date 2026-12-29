using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(TuningRules.TryPrice("Engine",1,100,100000,out int price)&&price==250,"original price formula");
Check(!TuningRules.TryPrice("Engine",-2,100,100000,out _)&&!TuningRules.TryPrice("unknown",1,100,50000,out _)&&!TuningRules.TryPrice("Engine",4,100,100000,out _),"invalid category/index");
Check(TuningRules.TryPrice("WindowTint",3,100,100000,out price)&&price==150&&TuningRules.Parts(25000)==6&&!TuningRules.Selection(2,"Engine",0,0,0,0,0),"original tint tariff, rounded bulk stock and aircraft restrictions");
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
const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"Запчасти\",\"Ordered\":false},{\"Price\":8,\"Lefts\":7,\"Name\":\"Other\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=12,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
string plate=("SF"+tag[^6..]).ToUpperInvariant(),nativePlate=("SN"+tag[^6..]).ToUpperInvariant(),orgPlate=("SO"+tag[^6..]).ToUpperInvariant();
int car=db.InsertWithInt32Identity(new Vehicles{Holder=owner,Number=plate,Model="adder",Health=400,Fuel=45,Components="{\"Engine\":-1}",Tag="",Keynum=4});
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=ownerId,Name=tag+"Org",Ranks="{}",Departments="{}",Status=1});
db.Insert(new Orgvehicles{Organization=org,Number=orgPlate,Model="adder",Position=0,Rank=2,Components="{}",Petrol=50});

var key=new ItemsData{DataId=$"char_{buyer}",Location="inventory",ItemId=19,ItemCount=1,SlotId=0,ItemData=$"{car}_4"};key.AutoId=db.InsertWithInt32Identity(key);
var q=new TuningQuote{Actor=buyer,Login=login,Name=buyerName,Mode=0,VehicleId=car,Plate=plate,Model="adder",Owner=owner,KeyNum=4,Key=key,BizId=biz,BizBankId=shopBank,BizOwner=owner,Markup=100,Stock=80,ModelPrice=100000,Category="Engine",Index=1,OtherIndex=0,R=0,G=0,B=0,Before="{\"Engine\":-1}",After="{\"Engine\":1}"};
Guid op=Guid.NewGuid();
VehicleTuningResult Buy()=>VehicleTuningStore.Buy(db,q,op,5000,stock,bank,200,now);
bool Clean()=>db.Characters.Single(c=>c.Uuid==buyer).Money==5000&&db.Money.Single(m=>m.Id==bank).Balance==200&&db.Vehicles.Single(v=>v.AutoId==car).Components==q.Before&&db.Businesses.Single(b=>b.Id==biz).Products==stock&&db.Businesshistory.Count(h=>h.Bizid==biz)==0;
try{
Check(TuningRules.Valid(q),"valid shared-key commercial tuning");
db.ItemsData.Where(x=>x.AutoId==key.AutoId).Set(x=>x.ItemData,"old").Update();Check(Buy()==null&&Clean(),"stale key before stock or debit");db.ItemsData.Where(x=>x.AutoId==key.AutoId).Set(x=>x.ItemData,key.ItemData).Update();
q.After="{\"Engine\":2}";Check(Buy()==null&&Clean(),"invalid component mutation");q.After="{\"Engine\":1}";
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON vehicle_tuning_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back all effects");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return VehicleTuningStore.Buy(conn,q,op,5000,stock,bank,200,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent purchase exactly once");var result=race.Single(x=>x!=null);
Check(result.Cash==4750&&result.Bank==450&&result.Stock==79&&db.Vehicles.Single(v=>v.AutoId==car).Components==q.After&&db.Businesshistory.Count(h=>h.Bizid==biz)==1,"exact cash stock profit customization and history");
Check(Buy()==null,"replay before ACK");
db.Businesshistory.Where(x=>x.Autoid==result.Receipt.HistoryId).Set(x=>x.Price,249).Update();
Check(!VehicleTuningStore.Reconcile(db,result.Receipt),"startup history divergence refuses ACK");db.Businesshistory.Where(x=>x.Autoid==result.Receipt.HistoryId).Set(x=>x.Price,250).Update();
Check(VehicleTuningStore.Reconcile(db,result.Receipt)&&!VehicleTuningStore.MarkPublished(db,result.Receipt),"exact startup receipt ACK");
q.Mode=2;q.BizId=-1;q.BizBankId=0;q.BizOwner=null;q.Stock=0;q.Category="WindowTint";q.Index=3;q.Before="{\"WindowTint\":-1}";q.After="{\"WindowTint\":3}";
db.Vehicles.Where(x=>x.AutoId==car).Set(x=>x.Components,q.Before).Update();
var ring=new ItemsData{DataId=$"char_{buyer}",Location="inventory",ItemId=41,ItemCount=1,SlotId=1,ItemData=""};ring.AutoId=db.InsertWithInt32Identity(ring);
key.DataId=$"CarKey_{ring.AutoId}";key.Location="CarKey";
db.ItemsData.Where(x=>x.AutoId==key.AutoId).Set(x=>x.DataId,key.DataId).Set(x=>x.Location,key.Location).Update();q.Ring=ring;
try{
var state=VehicleTuningStore.Buy(db,q,Guid.NewGuid(),4750,null,0,0,now);
Check(state!=null&&state.Cash==4600&&db.Vehicles.Single(x=>x.AutoId==car).Components==q.After&&db.Money.Single(x=>x.Id==bank).Balance==450&&VehicleTuningStore.Reconcile(db,state.Receipt),"state tuning through exact equipped keyring, no business stock or bank");
}finally{db.ItemsData.Where(x=>x.AutoId==ring.AutoId).Delete();}
db.Organizations.Where(x=>x.Organization==org).Set(x=>x.OwnerUUID,buyer).Set(x=>x.Ranks,OrgVehicleGovSaleStore.DefaultRanksJson()).Update();
db.Orgvehicles.Where(x=>x.Organization==org&&x.Number==orgPlate).Set(x=>x.Components,"{\"Engine\":-1}").Update();
db.Insert(new Orgranks{Uuid=buyer,Id=org,Name=buyerName,Rank=0,Access="[]",@lock="[]",DepartmentId=0,DepartmentRank=0,Date=now});
q.Mode=1;q.VehicleId=0;q.OrgId=org;q.OrgSlot=0;q.OrgRank=2;q.Plate=orgPlate;q.Key=null;q.Ring=null;q.Owner=null;q.Category="Engine";q.Index=1;q.Before="{\"Engine\":-1}";q.After="{\"Engine\":1}";
q.Auth=new OrgVehicleGovSaleSnapshot{Uuid=buyer,OrgId=org,OwnerUuid=buyer,Login=login,ActorName=buyerName,MemberRank=0,DepartmentId=0,DepartmentRank=0,Joined=now,Access="[]",Lock="[]",Ranks=OrgVehicleGovSaleStore.DefaultRanksJson(),Departments="{}",OrgStatus=true};
q.Auth.MemberRank=1;Check(VehicleTuningStore.Buy(db,q,Guid.NewGuid(),4600,null,0,0,now)==null,"stale persisted organization rank denies tuning");q.Auth.MemberRank=0;
var family=VehicleTuningStore.Buy(db,q,Guid.NewGuid(),4600,null,0,0,now);
Check(family!=null&&family.Cash==4350&&db.Orgvehicles.Single(x=>x.Organization==org).Components==q.After&&VehicleTuningStore.Reconcile(db,family.Receipt),"actual organization owner permission, no artificial rank gate, exact fleet mutation");

Console.WriteLine($"{checks} tuning checks passed.");
}finally{
db.GetTable<VehicleTuningReceipt>().Where(x=>x.Actor==buyer).Delete();db.ItemsData.Where(x=>x.AutoId==key.AutoId).Delete();db.Businesshistory.Where(h=>h.Bizid==biz).Delete();db.Businesses.Where(b=>b.Id==biz).Delete();db.Orgvehicles.Where(v=>v.Organization==org).Delete();db.Orgranks.Where(x=>x.Id==org).Delete();db.Organizations.Where(o=>o.Organization==org).Delete();db.Vehicles.Where(v=>v.AutoId==car).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==buyer||c.Uuid==ownerId).Delete();db.Money.Where(m=>m.Id==bank||m.Id==shopBank).Delete();
}
