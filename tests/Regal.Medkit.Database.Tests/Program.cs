using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
using System.Text.Json;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
var tag="medkit_"+Guid.NewGuid().ToString("N")[..12];var now=DateTime.Now;int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
int accessId=(int)RankToAccess.Medkit;string allow=JsonSerializer.Serialize(new[]{accessId}),empty="[]";
string ranks="{\"1\":"+allow+",\"2\":[]}";
string deps="{\"1\":{\"Name\":\"Dept\",\"Ranks\":{\"1\":{\"Name\":\"Allow\",\"Access\":"+allow+",\"Lock\":"+allow+"},\"2\":{\"Name\":\"Deny\",\"Access\":[],\"Lock\":"+allow+"}}}}";
var role=new MedkitSaleSnapshot{FractionId=8,Rank=2,DepartmentId=1,DepartmentRank=2,Access=empty,Lock=allow,RankAccess=ranks,Departments=deps};
Check(MedkitSaleStore.CanGrant(role),"medkit EMS leader default precedes personal denial");
role.Rank=1;Check(!MedkitSaleStore.CanGrant(role),"medkit personal denial precedes department");role.Access=allow;Check(MedkitSaleStore.CanGrant(role),"medkit personal grant precedes denial");
role.Access=empty;role.Lock=empty;role.DepartmentRank=1;Check(MedkitSaleStore.CanGrant(role),"medkit department grant precedes denial");role.DepartmentRank=2;Check(!MedkitSaleStore.CanGrant(role),"medkit department deny precedes rank");
role.DepartmentId=0;Check(MedkitSaleStore.CanGrant(role),"medkit faction rank fallback");role.RankAccess="{\"1\":"+allow+",\"1\":[]}";Check(!MedkitSaleStore.CanGrant(role),"medkit malformed duplicate role rejected");
Check(MedkitSaleStore.Split(510,out int fee,out int credit)&&fee==76&&credit==434,"nearest-even 15 percent exact conserved split");
Check(!MedkitSaleStore.Split(499,out _,out _)&&!MedkitSaleStore.Split(1501,out _,out _),"virtual medkit tariff bounds");
using var db=new ServerBD("MainDB");
Check(FinanceLedgerStore.ConfigureCapture(db),"finance migration ready");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Medkit','Buyer',5000,'','[]',0)");int buyer=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Medkit','Medic',100,'','[]',0)");int medic=db.Execute<int>("SELECT LAST_INSERT_ID()");
Accounts NewAccount(string login,int uuid)=>new(){Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
string buyerLogin=tag+"_buyer",medicLogin=tag+"_medic";db.Insert(NewAccount(buyerLogin,buyer));db.Insert(NewAccount(medicLogin,medic));
var city=db.Fractions.Single(f=>f.Id==6);var issuer=db.Fractions.Single(f=>f.Id==8);var savedRanks=db.Fractionranks.Where(r=>r.Fraction==8).ToList();
db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,1000).Update();db.Fractions.Where(f=>f.Id==8).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==8).Delete();db.Insert(new Fractionranks{Fraction=8,Rank=1,Name="Medic",Access=allow});db.Insert(new Fractionranks{Fraction=8,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=medic,Name="Medkit_Medic",Id=8,Rank=1,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
var q=new MedkitSaleSnapshot{Buyer=buyer,Medic=medic,BuyerName="Medkit_Buyer",MedicName="Medkit_Medic",BuyerLogin=buyerLogin,MedicLogin=medicLogin,FractionId=8,Rank=1,
    DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now,OnDuty=true,Amount=501};

var source=new ItemsData{DataId="char_"+medic,Location="inventory",SlotId=0,ItemId=1,ItemCount=3,ItemData="exact"};
source.AutoId=db.InsertWithInt32Identity(source);q.Source=source;
var dest=new ItemsData{DataId="char_"+buyer,Location="inventory",SlotId=1,ItemId=1,ItemCount=2,ItemData="exact"};
dest.AutoId=db.InsertWithInt32Identity(dest);
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash(int id)=>db.Characters.Single(c=>c.Uuid==id).Money.Value;
int City()=>db.Fractions.Single(f=>f.Id==6).Money;
int Count(int id)=>db.ItemsData.Single(x=>x.AutoId==id).ItemCount.Value;
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor IN (@b,@m)",new DataParameter("b",buyer),new DataParameter("m",medic));
int Delta(int id)=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE actor=@a AND source='medkit'",new DataParameter("a",id));
bool Unchanged()=>Events()==0&&Cash(buyer)==5000&&Cash(medic)==100&&City()==1000&&Count(source.AutoId)==3&&Count(dest.AutoId)==2&&
    !db.GetTable<MedkitSaleReceipt>().Any(r=>r.Operation==token)&&db.ItemsData.Count(x=>x.DataId=="char_"+buyer)==1;
MedkitSaleStatus Sell(out MedkitSaleReceipt result,int cash=5000,int treasury=1000,int slot=1,ItemsData target=null)=>
    MedkitSaleStore.Settle(db,q,op,cash,100,treasury,1100,MedkitSaleStore.Plan(q,slot,target??dest),out result,FinanceLedgerStore.AppendMedkit);
try
{
    var intents=new MedkitSaleIntentStore();var oa=new object();var oc=new object();var os=new object();var pa=new object();var pc=new object();var ps=new object();var member=new object();var faction=new object();
    var intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now);
    Check(intent!=null&&intents.Take(buyer,intent.Token,pa,pc,new object(),now)==null&&intents.Take(medic,intent.Token,pa,pc,ps,now)==null,"exact medkit buyer token/session");
    Check(intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,now)&&!intent.Matches(q,oa,oc,new object(),pa,pc,ps,member,faction,now),"exact medkit medic session");
    source.ItemCount=2;Check(!intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,now),"quoted item identity and quantity immutable");source.ItemCount=3;
    Check(intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now)==null&&intents.Take(buyer,intent.Token,pa,pc,ps,now)==intent&&intents.Take(buyer,intent.Token,pa,pc,ps,now)==null,"one live intent and single use");
    intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now);Check(intents.Take(buyer,intent.Token,pa,pc,ps,now.AddMinutes(2))==null,"medkit offer expires");
    q.OnDuty=false;Check(Sell(out _)==MedkitSaleStatus.Rejected&&Unchanged(),"off-duty medic rejected");q.OnDuty=true;
    q.Amount=1501;Check(Sell(out _)==MedkitSaleStatus.Rejected&&Unchanged(),"high price rejected");q.Amount=501;
    Check(Sell(out _,cash:500)==MedkitSaleStatus.Rejected&&Unchanged(),"insufficient cash rejected");
    Check(Sell(out _,cash:4999)==MedkitSaleStatus.ReloadRequired&&Unchanged(),"stale wallet rejected");
    Check(Sell(out _,treasury:999)==MedkitSaleStatus.TreasuryConflict&&Unchanged(),"stale city treasury rejected");
    db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,allow).Update();Check(Sell(out _)==MedkitSaleStatus.Rejected&&Unchanged(),"revoked medic cannot sell");db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,empty).Update();
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,allow).Update();
        var pending=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return MedkitSaleStore.Settle(waiting,q,op,5000,100,1000,1100,MedkitSaleStore.Plan(q,1,dest),out _,FinanceLedgerStore.AppendMedkit);});
        await Task.Delay(50);tx.Commit();
        Check(await pending==MedkitSaleStatus.Rejected&&Unchanged(),"concurrent medic revocation wins");db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,empty).Update();
    }
    db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemData,"changed").Update();
    Check(Sell(out _)==MedkitSaleStatus.ReloadRequired&&Cash(buyer)==5000&&Count(dest.AutoId)==2,"stale source metadata rejected");db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemData,"exact").Update();
    db.ItemsData.Where(x=>x.AutoId==dest.AutoId).Set(x=>x.ItemCount,3).Update();
    Check(Sell(out _)==MedkitSaleStatus.ReloadRequired&&Cash(buyer)==5000&&Count(source.AutoId)==3,"stale buyer slot rejected");db.ItemsData.Where(x=>x.AutoId==dest.AutoId).Set(x=>x.ItemCount,2).Update();
    var extra=new ItemsData{DataId="char_"+buyer,Location="fastSlots",SlotId=0,ItemId=1,ItemCount=8,ItemData=""};extra.AutoId=db.InsertWithInt32Identity(extra);
    Check(Sell(out _)==MedkitSaleStatus.Rejected&&Cash(buyer)==5000&&Count(source.AutoId)==3,"total character capacity includes fast slots");db.ItemsData.Where(x=>x.AutoId==extra.AutoId).Delete();
    Check(MedkitSaleStore.Plan(q,99,null)!=null&&MedkitSaleStore.Plan(q,100,null)==null&&MedkitSaleStore.Plan(q,1,source)==null,"out-of-bounds destination and foreign stack rejected");
    var bad=MedkitSaleStore.Plan(q,1,dest);bad[1].After.ItemCount++;
    Check(MedkitSaleStore.Settle(db,q,op,5000,100,1000,1100,bad,out _)==MedkitSaleStatus.Rejected&&Unchanged(),"tampered transfer cannot mint excess units");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON medkit_sale_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced medkit receipt failure'; END IF; END");
    try{bool failed=false;try{Sell(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back item, cash and treasury");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={medic} AND NEW.source='medkit' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced medic capture failure'; END IF; END");
    try{bool failed=false;try{Sell(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"second finance event rolls back item, cash, treasury, receipt and buyer event");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return MedkitSaleStore.Settle(conn,q,op,5000,100,1000,1100,MedkitSaleStore.Plan(q,1,dest),out _,FinanceLedgerStore.AppendMedkit);}catch(MySqlConnector.MySqlException){return MedkitSaleStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return MedkitSaleStatus.Rejected;}})));
    Check(race.Count(x=>x==MedkitSaleStatus.Applied)==1&&Cash(buyer)==4499&&Cash(medic)==175&&City()==1526&&Count(source.AutoId)==2&&Count(dest.AutoId)==3,"concurrent merge commits precisely one conserved purchase");
    Check(Events()==2&&Delta(buyer)==-501&&Delta(medic)==75,"buyer full expense and actual commission only");
    source.ItemCount=2;q.Source=source;
    Check(MedkitSaleStore.Settle(db,q,op,4499,175,1526,1526,MedkitSaleStore.Plan(q,2,null),out _,FinanceLedgerStore.AppendMedkit)==MedkitSaleStatus.Rejected,"old receipt cannot replay");
    Check(Events()==2&&Delta(buyer)==-501&&Delta(medic)==75,"replay adds no finance events");
    var split=MedkitSaleStore.Plan(q,2,null);Guid next=Guid.NewGuid();
    Check(MedkitSaleStore.Settle(db,q,next,4499,175,1526,1526,split,out var splitReceipt,FinanceLedgerStore.AppendMedkit)==MedkitSaleStatus.Applied&&splitReceipt.TargetItem!=source.AutoId&&Count(source.AutoId)==1&&Count(splitReceipt.TargetItem)==1,"split creates one distinct SQL identity");
    source.ItemCount=1;q.Source=source;
    var move=MedkitSaleStore.Plan(q,3,null);
    Check(MedkitSaleStore.Settle(db,q,Guid.NewGuid(),3998,250,1952,1952,move,out var moveReceipt,FinanceLedgerStore.AppendMedkit)==MedkitSaleStatus.Applied&&moveReceipt.TargetItem==source.AutoId&&db.ItemsData.Single(x=>x.AutoId==source.AutoId).DataId=="char_"+buyer&&Cash(buyer)==3497,"last unit moves existing SQL identity");
    Check(Events()==6&&Delta(buyer)==-1503&&Delta(medic)==225,"split and move each record exact personal deltas");
    Console.WriteLine($"{checks} medkit sale checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<MedkitSaleReceipt>().Where(r=>r.Buyer==buyer).Delete();db.Execute("DELETE FROM regal_finance_events WHERE actor IN (@b,@m)",new DataParameter("b",buyer),new DataParameter("m",medic));
    db.ItemsData.Where(x=>x.DataId=="char_"+medic||x.DataId=="char_"+buyer).Delete();
    db.Fracranks.Where(r=>r.Uuid==medic).Delete();db.Fractionranks.Where(r=>r.Fraction==8).Delete();foreach(var rank in savedRanks)db.Insert(rank);
    db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,city.Money).Update();db.Fractions.Where(f=>f.Id==8).Set(f=>f.Departments,issuer.Departments).Update();
    db.Accounts.Where(a=>a.Login==buyerLogin||a.Login==medicLogin).Delete();db.Characters.Where(c=>c.Uuid==buyer||c.Uuid==medic).Delete();
}
