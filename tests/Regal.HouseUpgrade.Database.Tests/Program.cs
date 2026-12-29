using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(HouseUpgradeStore.Price(1)==2500&&HouseUpgradeStore.Price(2)==3000&&HouseUpgradeStore.Price(3)==0,"original fixed home flag prices");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var cfg=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
cfg.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(cfg.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{cfg});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="HU"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',10000,100,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
int house=1300000+actor,garage=house+1,bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=77});
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house.ToString(),Owner=name,Type=2,Position="{}",Price=20000,Garage=garage,Bank=bank,Roommates="{\"Other_User\":{\"isPark\":true}}",Locked=0,Healkit=null,Alarm=0});
var q=new HouseUpgradeQuote{Actor=actor,Login=login,Owner=name,House=house,Type=2,MarketPrice=20000,Bank=bank,Garage=garage,Epoch=1,Action=1,Healkit=false,Alarm=false};
var op=Guid.NewGuid();
HouseUpgradeReceipt Buy(int cash=10000)=>HouseUpgradeStore.Buy(db,q,op,cash,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==10000&&db.Houses.Single(x=>x.Id==house.ToString()).Healkit==null&&db.Houses.Single(x=>x.Id==house.ToString()).Alarm==0;
try{
Check(HouseUpgradeStore.Valid(q)&&Clean(),"legacy null medkit normalized only as false");
var intents=new HouseUpgradeIntentStore();var p=new object();var a=new object();var c=new object();var s=new object();var h=new object();
var offer=intents.Issue(q,p,a,c,s,h,now);
Check(offer!=null&&offer.Matches(q,p,a,c,s,h,now)&&!offer.Matches(q,p,a,c,new object(),h,now),"exact current session");
q.Epoch++;Check(!offer.Matches(q,p,a,c,s,h,now),"stale ownership epoch");q.Epoch--;
Check(intents.Take(actor,2,offer.Token,p,a,c,s,now)==null&&intents.Take(actor,1,offer.Token,p,a,c,s,now)==offer&&intents.Take(actor,1,offer.Token,p,a,c,s,now)==null,"action-specific one-use token");
q.Type=7;Check(Buy()==null&&Clean(),"parking cannot buy flags");q.Type=2;
q.Owner+="x";Check(Buy()==null&&Clean(),"stale owner");q.Owner=name;
Check(Buy(9999)==null&&Buy(2000)==null&&Clean(),"stale and insufficient cash");
db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Alarm,(sbyte)1).Update();Check(Buy()==null,"stale unrelated flag");db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Alarm,(sbyte)0).Update();
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON house_upgrade_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='failure'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back flag and cash");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return HouseUpgradeStore.Buy(conn,q,op,10000,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent payment exactly once");var r=race.Single(x=>x!=null);
Check(db.Characters.Single(x=>x.Uuid==actor).Money==7500&&db.Houses.Single(x=>x.Id==house.ToString()).Healkit==1&&db.Money.Single(x=>x.Id==bank).Balance==77&&db.Accounts.Single(x=>x.Login==login).Redbucks==100,"exact home flag, cash, no reserve/RB change");
Check(HouseUpgradeStore.HasPending(db,house,actor)&&Buy()==null,"pending scope and replay rejected");
var release=new HouseReleaseSnapshot{Id=house,Uuid=actor,Type=2,Price=20000,BankId=bank,Balance=77,GarageId=garage,GarageBaseType=0,GarageUpgrade=-1,GarageSlots="{}",Owner=name,Login=login,BankHolder=tag,Roommates="{\"Other_User\":{\"isPark\":true}}"};
using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted)){Check(!HouseReleaseStore.ResetAssetWithinTransaction(db,release),"actual competing property release denies pending paid upgrade");}

db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Alarm,(sbyte)1).Update();Check(!HouseUpgradeStore.Reconcile(db,r),"divergent flag denies ACK");db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Alarm,(sbyte)0).Update();
Check(HouseUpgradeStore.Reconcile(db,r)&&!HouseUpgradeStore.Reconcile(db,r),"exact startup proof");
q.Healkit=true;q.Action=2;op=Guid.NewGuid();r=Buy(7500);
Check(r!=null&&r.CashAfter==4500&&db.Houses.Single(x=>x.Id==house.ToString()).Alarm==1&&db.Houses.Single(x=>x.Id==house.ToString()).Healkit==1&&HouseUpgradeStore.Reconcile(db,r),"second legitimate flag preserves first");
Console.WriteLine($"{checks} home upgrade checks passed.");
}finally{db.GetTable<HouseUpgradeReceipt>().Where(x=>x.Actor==actor).Delete();db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
