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
string tag="PT"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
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

const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"Корм для животных\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=14,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
int houseId=Random.Shared.Next(20000000,90000000);string house=houseId.ToString();
db.Insert(new Houses{Id=house,Owner=buyerName,Type=3,Position="{}",Price=10000,Locked=1,Garage=0,Bank=0,Roommates="[]"});
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.PetName,"null").Update();
var q=new PetPurchaseQuote{Actor=buyer,Login=login,Name=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,Price=100,Stock=80,HouseId=houseId,HouseType=3,Before="null",Pet="Husky"};
Guid op=Guid.NewGuid();PetPurchaseResult Buy()=>PetPurchaseStore.Buy(db,q,op,5000,stock,bank,200,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&db.Characters.Single(x=>x.Uuid==buyer).PetName=="null"&&db.Money.Single(x=>x.Id==bank).Balance==200&&db.Businesses.Single(x=>x.Id==biz).Products==stock;
try{
Check(PetPurchaseStore.Valid(q),"configured pet valid");
q.Pet="arbitrary";Check(Buy()==null&&Clean(),"invalid unoffered pet name denied");q.Pet="Husky";
q.HouseType=7;Check(Buy()==null&&Clean(),"parking is not a pet home");q.HouseType=3;
q.Price=1;Check(Buy()==null&&Clean(),"stale tariff denied");q.Price=100;
db.Houses.Where(x=>x.Id==house).Set(x=>x.Owner,owner).Update();Check(Buy()==null&&Clean(),"former owner cannot buy against stale house");db.Houses.Where(x=>x.Id==house).Set(x=>x.Owner,buyerName).Update();
db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,10).Update();Check(Buy()==null&&Clean(),"wrong business type denied");db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,14).Update();
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON pet_purchase_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"rollback cash stock profit and pet");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return PetPurchaseStore.Buy(d,q,op,5000,stock,bank,200,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact pet once");var result=race.Single(x=>x!=null);var r=result.Receipt;
Check(result.Cash==4900&&result.Bank==300&&result.Stock==79&&db.Characters.Single(x=>x.Uuid==buyer).PetName=="Husky"&&db.Businesshistory.Count(x=>x.Bizid==biz)==1,"exact pet and one stock/profit/history");
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.PetName,"Pug").Update();Check(!PetPurchaseStore.Reconcile(db,r),"divergent pet denies stale recovery");db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.PetName,"Husky").Update();
Check(PetPurchaseStore.Reconcile(db,r)&&Buy()==null,"exact receipt no replay");
q.Before="Husky";q.Pet="Cat";q.Stock=79;
result=PetPurchaseStore.Buy(db,q,Guid.NewGuid(),4900,result.Products,bank,300,now);
Check(result!=null&&db.Characters.Single(x=>x.Uuid==buyer).PetName=="Cat"&&PetPurchaseStore.Reconcile(db,result.Receipt),"ordinary pet replacement remains valid");
Console.WriteLine($"{checks} pet purchase database checks passed.");
}finally{db.GetTable<PetPurchaseReceipt>().Where(x=>x.Actor==buyer).Delete();db.Houses.Where(x=>x.Id==house).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
