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
string tag="VC"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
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


const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"Патроны\"},{\"Price\":100,\"Lefts\":30,\"Name\":\"Модификации\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=6,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Licenses,"[false,false,false,false,false,false,true,false,false]").Update();
var q=new VirtualCatalogQuote{Actor=buyer,Login=login,Name=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,Kind=1,Product="Патроны",CatalogPrice=4,Markup=100,Count=10,Price=40,Quantity=4,Stock=80,ItemId=200,Stack=30,CarryLimit=90,Data=""};
var initial=new ItemsData{DataId="char_"+buyer,Location="inventory",SlotId=2,ItemId=200,ItemCount=25,ItemData=""};initial.AutoId=db.InsertWithInt32Identity(initial);
ItemsData[] rows={initial};
Guid op=Guid.NewGuid();VirtualCatalogResult Buy()=>VirtualCatalogStore.Buy(db,q,op,5000,stock,bank,200,rows,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&db.Money.Single(x=>x.Id==bank).Balance==200&&db.Businesses.Single(x=>x.Id==biz).Products==stock&&FactionResourceTransferStore.EqualScope(rows,db.ItemsData.Where(x=>x.DataId=="char_"+buyer).ToArray());
try{
Check(VirtualCatalogStore.Valid(q),"valid catalog quantity and stock price");
q.Count=int.MaxValue;Check(Buy()==null&&Clean(),"arithmetic or carrying overflow denies");q.Count=10;
q.Price=1;Check(Buy()==null&&Clean(),"stale tariff denied");q.Price=40;
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Licenses,"[false,false,false,false,false,false,false,false,false]").Update();Check(Buy()==null&&Clean(),"revoked persisted virtual shop license denied");db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Licenses,"[false,false,false,false,false,false,true,false,false]").Update();
db.ItemsData.Where(x=>x.AutoId==initial.AutoId).Set(x=>x.ItemCount,26).Update();Check(Buy()==null,"stale stack snapshot denies");db.ItemsData.Where(x=>x.AutoId==initial.AutoId).Set(x=>x.ItemCount,25).Update();
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON virtual_catalog_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"rollback stock cash profit and split grant");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return VirtualCatalogStore.Buy(d,q,op,5000,stock,bank,200,rows,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact purchase once");var result=race.Single(x=>x!=null);var r=result.Receipt;
Check(result.Cash==4960&&result.Bank==240&&result.Stock==76&&result.After.Sum(x=>x.ItemCount)==35&&result.After.Length==2&&db.Businesshistory.Count(x=>x.Bizid==biz)==1,"exact stack split identity and one charge");
q.Stock=76;
Check(VirtualCatalogStore.Buy(db,q,Guid.NewGuid(),4960,result.Products,bank,240,result.After,now)==null,"unacknowledged exact actor and shop block fresh purchase");
q.Stock=80;
r.Count++;Check(!VirtualCatalogStore.Reconcile(db,r),"tampered receipt quantity rejects");r.Count--;
Check(VirtualCatalogStore.Reconcile(db,r)&&Buy()==null,"exact receipt no replay");
q.Kind=2;q.Product="Модификации";q.CatalogPrice=100;q.Markup=100;q.Count=1;q.Price=100;q.Quantity=1;q.Stock=30;q.ItemId=201;q.Stack=1;q.CarryLimit=1;q.Data="100_200";
result=VirtualCatalogStore.Buy(db,q,Guid.NewGuid(),4960,result.Products,bank,240,result.After,now);
Check(result!=null&&result.After.Count(x=>x.ItemId==201&&x.ItemData==q.Data)==1&&VirtualCatalogStore.Reconcile(db,result.Receipt),"exact virtual component metadata grant");
Console.WriteLine($"{checks} virtual catalog database checks passed.");
}finally{db.GetTable<VirtualCatalogReceipt>().Where(x=>x.Actor==buyer).Delete();db.ItemsData.Where(x=>x.DataId=="char_"+buyer).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
