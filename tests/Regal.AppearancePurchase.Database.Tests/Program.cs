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
string tag="AP"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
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
const string stock="[{\"Price\":80,\"Lefts\":80,\"Name\":\"Расходники\"},{\"Price\":100,\"Lefts\":7,\"Name\":\"Парики\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=10,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
var row=new Customizations{Uuid=buyer,Gender=1,Parents="{}",Features="[]",Appearance="["+string.Join(",",Enumerable.Repeat("{\"Value\":255,\"Opacity\":1,\"Color\":0}",13))+"]",Hair="{\"Hair\":1,\"Color\":0,\"HighlightColor\":0}",Tattoos="{\"0\":[],\"1\":[],\"2\":[],\"3\":[],\"4\":[],\"5\":[]}",Eyec=0,Iscreated=1};
db.Insert(row);db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Gender,(sbyte?)1).Update();
var q=new AppearancePurchaseQuote{Actor=buyer,Login=login,Name=buyerName,Gender=true,BizId=biz,BizType=10,BizBankId=shopBank,Owner=owner,Markup=100,CatalogPrice=100,Price=100,Stock=80,Quantity=1,Kind=1,CatalogId=2,Color=3,Highlight=4,Before=row};
Guid op=Guid.NewGuid();AppearancePurchaseResult Buy()=>AppearancePurchaseStore.Buy(db,q,op,5000,stock,bank,200,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&db.Money.Single(x=>x.Id==bank).Balance==200&&AppearancePurchaseStore.SameAppearance(db.Customization.Single(x=>x.Uuid==buyer),row)&&db.Businesses.Single(x=>x.Id==biz).Products==stock;
try{
Check(AppearancePurchaseStore.Valid(q)&&AppearancePurchaseStore.Plan(q)!=null,"valid only server-selected new hair state");
q.Opacity=float.NaN;q.Kind=3;q.Slot=1;Check(Buy()==null&&Clean(),"invalid overlay opacity denied");q.Kind=1;q.Opacity=0;q.Slot=0;
q.Price=1;Check(Buy()==null&&Clean(),"stale exact configured tariff denied");q.Price=100;
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON appearance_purchase_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"rollback cash stock profit and appearance");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return AppearancePurchaseStore.Buy(d,q,op,5000,stock,bank,200,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact appearance once");var result=race.Single(x=>x!=null);var r=result.Receipt;
Check(result.Cash==4900&&result.Bank==300&&result.Stock==79&&AppearancePurchaseStore.SameAppearance(db.Customization.Single(x=>x.Uuid==buyer),result.After)&&result.After.Parents==row.Parents&&result.After.Tattoos==row.Tattoos,"exact purchased hair only and one stock/profit/history");
db.Customization.Where(x=>x.Uuid==buyer).Set(x=>x.Eyec,3).Update();Check(!AppearancePurchaseStore.Reconcile(db,r),"divergent unrelated appearance denies stale recovery");db.Customization.Where(x=>x.Uuid==buyer).Set(x=>x.Eyec,row.Eyec).Update();
Check(AppearancePurchaseStore.Reconcile(db,r)&&Buy()==null,"exact receipt no replay");
q.Before=result.After;q.Kind=2;q.CatalogId=4;q.Stock=79;
result=AppearancePurchaseStore.Buy(db,q,Guid.NewGuid(),4900,result.Products,bank,300,now);
Check(result!=null&&result.After.Eyec==4&&result.After.Hair==q.Before.Hair&&AppearancePurchaseStore.Reconcile(db,result.Receipt),"eye purchase preserves hair");
q.Before=result.After;q.Kind=3;q.Slot=1;q.CatalogId=1;q.Color=4;q.Opacity=.5f;q.Stock=78;
result=AppearancePurchaseStore.Buy(db,q,Guid.NewGuid(),4800,result.Products,bank,400,now);
Check(result!=null&&result.After.Hair==q.Before.Hair&&result.After.Eyec==4&&AppearancePurchaseStore.Reconcile(db,result.Receipt),"overlay exact change only");
string tattooProducts="[{\"Price\":80,\"Lefts\":77,\"Name\":\"Расходники\"},{\"Price\":100,\"Lefts\":7,\"Name\":\"Татуировки\"}]";db.Businesses.Where(x=>x.Id==biz).Set(x=>x.Type,9).Set(x=>x.Products,tattooProducts).Update();q.BizType=9;q.Before=result.After;q.Kind=4;q.Slot=0;q.Stock=77;q.TattooDictionary="TestDict";q.TattooHash="TestHash";q.TattooSlots=new[]{1,2};
result=AppearancePurchaseStore.Buy(db,q,Guid.NewGuid(),4700,tattooProducts,bank,500,now);
Check(result!=null&&result.After.Tattoos.Contains("TestHash")&&result.After.Appearance==q.Before.Appearance&&AppearancePurchaseStore.Reconcile(db,result.Receipt),"tattoo exact append and unchanged prior appearance");
q.Before=result.After;q.Stock=76;Check(AppearancePurchaseStore.Buy(db,q,Guid.NewGuid(),4600,result.Products,bank,600,now)==null,"duplicate tattoo rejected before charge");
q.TattooHash="TESTHASH";Check(AppearancePurchaseStore.Plan(q)==null,"native-equivalent case alias tattoo duplicate denied");
Console.WriteLine($"{checks} appearance purchase database checks passed.");
}finally{db.GetTable<AppearancePurchaseReceipt>().Where(x=>x.Actor==buyer).Delete();db.Customization.Where(x=>x.Uuid==buyer).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
