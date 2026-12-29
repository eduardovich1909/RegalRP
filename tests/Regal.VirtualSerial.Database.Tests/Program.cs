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
string tag="VS"+Guid.NewGuid().ToString("N")[..8],login=tag+"buyer",buyerName=tag+"_Buyer",owner=tag+"_Owner";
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
int biz=Enumerable.Range(1000,18000).First(id=>!db.Businesses.Any(x=>x.Id==id)&&!db.Weapons.Any(x=>x.Id==id));



const string stock="[{\"Price\":100,\"Lefts\":80,\"Name\":\"VirtualTestItem\"}]";
db.Insert(new Businesses{Id=biz,Owner=owner,Type=6,Sellprice=10000,Products=stock,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
db.Characters.Where(x=>x.Uuid==buyer).Set(x=>x.Licenses,"[false,false,false,false,false,false,true,false,false]").Update();
db.Insert(new Weapons{Id=biz,Lastserial=99998});
var first=VirtualCatalogStore.ReadSerialPlan(db,biz);int firstSerial=first.Serial;
var legacy=new ItemsData{DataId="char_"+ownerId,Location="inventory",SlotId=1,ItemId=200,ItemCount=1,ItemData=$"{firstSerial}_100"};legacy.AutoId=db.InsertWithInt32Identity(legacy);
var plan=VirtualCatalogStore.ReadSerialPlan(db,biz);
Check(plan!=null&&plan.Serial!=firstSerial&&plan.Before==99998&&plan.After==1,"existing virtual identity skipped across original wrap");
var q=new VirtualCatalogQuote{Actor=buyer,Login=login,Name=buyerName,BizId=biz,BizBankId=shopBank,Owner=owner,Kind=3,Product="VirtualTestItem",CatalogPrice=100,Markup=100,Count=1,Price=100,Quantity=1,Stock=80,ItemId=201,Stack=1,CarryLimit=3,Data=$"{plan.Serial}_100",SerialPlan=plan,GroupIds=new[]{200,201},GroupLimit=3};
ItemsData[] rows=Array.Empty<ItemsData>();
Guid op=Guid.NewGuid();VirtualCatalogResult Buy()=>VirtualCatalogStore.Buy(db,q,op,5000,stock,bank,200,rows,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==buyer).Money==5000&&db.Money.Single(x=>x.Id==bank).Balance==200&&db.Businesses.Single(x=>x.Id==biz).Products==stock&&db.Weapons.Single(x=>x.Id==biz).Lastserial==99998&&!db.ItemsData.Any(x=>x.DataId=="char_"+buyer);
try{
Check(VirtualCatalogStore.Valid(q),"valid configured virtual item and exact serial");
var fullGroup=Enumerable.Range(0,3).Select(i=>new ItemsData{AutoId=i+100,DataId="char_"+buyer,Location=i==0?"fastSlots":"inventory",SlotId=(short)i,ItemId=200,ItemCount=1,ItemData=$"999{i}_100"}).ToArray();
Check(VirtualCatalogStore.Plan(q,fullGroup)==null,"existing virtual group carrying cap across owned locations");
Check(VirtualCatalogStore.Plan(q,fullGroup.Take(2).ToArray())!=null,"ordinary permitted group capacity retained");
q.Data="1_100";Check(Buy()==null&&Clean(),"forged virtual identity denied");q.Data=$"{plan.Serial}_100";
db.Weapons.Where(x=>x.Id==biz).Set(x=>x.Lastserial,103).Update();Check(Buy()==null,"stale serial counter denied");db.Weapons.Where(x=>x.Id==biz).Set(x=>x.Lastserial,99998).Update();
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON virtual_catalog_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch{failed=true;}Check(failed&&Clean(),"rollback exact serial cash stock profit and item");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return VirtualCatalogStore.Buy(d,q,op,5000,stock,bank,200,rows,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent unique virtual identity once");var result=race.Single(x=>x!=null);var r=result.Receipt;
Check(result.Cash==4900&&result.Bank==300&&result.Stock==79&&result.After.Single().ItemData==q.Data&&db.Weapons.Single(x=>x.Id==biz).Lastserial==plan.After&&r.Serial==plan.Serial,"exact item and serial update in same durable purchase");
db.Weapons.Where(x=>x.Id==biz).Set(x=>x.Lastserial,30).Update();Check(!VirtualCatalogStore.Reconcile(db,r),"divergent serial counter denies ACK");db.Weapons.Where(x=>x.Id==biz).Set(x=>x.Lastserial,plan.After).Update();
Check(VirtualCatalogStore.Reconcile(db,r)&&Buy()==null,"exact receipt and no replay");
db.ItemsData.Where(x=>x.DataId=="char_"+buyer).Delete();db.Weapons.Where(x=>x.Id==biz).Set(x=>x.Lastserial,0).Update();
var next=VirtualCatalogStore.ReadSerialPlan(db,biz);Check(next!=null&&next.Serial!=plan.Serial,"previous receipt prevents identity reuse even after item deletion");
db.Weapons.Where(x=>x.Id==biz).Delete();var fresh=VirtualCatalogStore.ReadSerialPlan(db,biz);Check(fresh!=null&&!fresh.Exists&&fresh.Before==1,"new shop exact missing-row plan");
q.SerialPlan=fresh;q.Data=$"{fresh.Serial}_100";q.Stock=79;
var second=VirtualCatalogStore.Buy(db,q,Guid.NewGuid(),4900,result.Products,bank,300,Array.Empty<ItemsData>(),now);
Check(second!=null&&second.Receipt.SerialExists==false&&db.Weapons.Single(x=>x.Id==biz).Lastserial==fresh.After&&VirtualCatalogStore.Reconcile(db,second.Receipt),"missing legacy counter created atomically with exact item");

Check(VirtualCatalogStore.ReadSerialPlan(db,int.MaxValue)==null,"virtual namespace overflow rejected");
Console.WriteLine($"{checks} virtual serial database checks passed.");
}finally{db.GetTable<VirtualCatalogReceipt>().Where(x=>x.Actor==buyer).Delete();db.ItemsData.Where(x=>x.AutoId==legacy.AutoId||x.DataId=="char_"+buyer).Delete();db.Weapons.Where(x=>x.Id==biz).Delete();db.Businesshistory.Where(x=>x.Bizid==biz).Delete();db.Businesses.Where(x=>x.Id==biz).Delete();db.Money.Where(x=>x.Id==bank||x.Id==shopBank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==buyer||x.Uuid==ownerId).Delete();}
