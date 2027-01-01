using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Character;
using NeptuneEvo.Table.Models;
using System.Text.Json;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
var tag="heal_"+Guid.NewGuid().ToString("N")[..12];var now=DateTime.Now;int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
int accessId=(int)RankToAccess.Heal;string allow=JsonSerializer.Serialize(new[]{accessId}),empty="[]";
string ranks="{\"1\":"+allow+",\"2\":[]}";
string deps="{\"1\":{\"Name\":\"Dept\",\"Ranks\":{\"1\":{\"Name\":\"Allow\",\"Access\":"+allow+",\"Lock\":"+allow+"},\"2\":{\"Name\":\"Deny\",\"Access\":[],\"Lock\":"+allow+"}}}}";
var role=new EmsHealSnapshot{FractionId=8,Rank=2,DepartmentId=1,DepartmentRank=2,Access=empty,Lock=allow,RankAccess=ranks,Departments=deps};
Check(EmsHealStore.CanGrant(role),"heal EMS leader default precedes personal denial");
role.Rank=1;Check(!EmsHealStore.CanGrant(role),"heal personal denial precedes department");role.Access=allow;Check(EmsHealStore.CanGrant(role),"heal personal grant precedes denial");
role.Access=empty;role.Lock=empty;role.DepartmentRank=1;Check(EmsHealStore.CanGrant(role),"heal department grant precedes denial");role.DepartmentRank=2;Check(!EmsHealStore.CanGrant(role),"heal department deny precedes rank");
role.DepartmentId=0;Check(EmsHealStore.CanGrant(role),"heal faction rank fallback");role.RankAccess="{\"1\":"+allow+",\"1\":[]}";Check(!EmsHealStore.CanGrant(role),"heal malformed duplicate role rejected");
var points=JsonSerializer.Deserialize<ZoneFixture[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"ems-heal-zone-fixtures.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
foreach(var point in points)Check(EmsHealRules.InHospital(point.X,point.Y,point.Z,point.Dimension)==point.Inside,$"server/client EMS zone parity {point.X},{point.Y},{point.Z},dim{point.Dimension}");
Check(!EmsHealRules.InHospital(double.NaN,-580,45,0)&&!EmsHealRules.InHospital(300,-580,double.PositiveInfinity,0),"non-finite coordinates rejected");
Check(EmsHealRules.Mode(true,false,true)==EmsHealMode.Invalid&&EmsHealRules.Mode(true,true,false)==EmsHealMode.Vehicle&&EmsHealRules.Mode(false,false,true)==EmsHealMode.Hospital&&EmsHealRules.Mode(false,false,false)==EmsHealMode.Invalid,"same ambulance required when both in vehicles, no hospital fallback");
Check(EmsHealRules.ValidVehicleModel(1171614426u)&&EmsHealRules.ValidVehicleModel(1500677296u)&&!EmsHealRules.ValidVehicleModel(123u),"original EMS model whitelist");
Check(EmsHealRules.Price(50,50,500)&&EmsHealRules.Price(500,50,500)&&!EmsHealRules.Price(49,50,500)&&!EmsHealRules.Price(501,50,500),"configurable tariff endpoints");
Check(!EmsHealRules.CanHeal(0)&&!EmsHealRules.CanHeal(100)&&EmsHealRules.CanHeal(1)&&EmsHealRules.CanHeal(99),"only living partially injured patient eligible");
using var db=new ServerBD("MainDB");
Check(FinanceLedgerStore.ConfigureCapture(db),"finance capture available on fresh schema");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Heal','Patient',5000,'','[]',0)");int patient=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Heal','Medic',100,'','[]',0)");int medic=db.Execute<int>("SELECT LAST_INSERT_ID()");
Accounts NewAccount(string login,int uuid)=>new(){Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
string patientLogin=tag+"_patient",medicLogin=tag+"_medic";db.Insert(NewAccount(patientLogin,patient));db.Insert(NewAccount(medicLogin,medic));
var city=db.Fractions.Single(f=>f.Id==6);var issuer=db.Fractions.Single(f=>f.Id==8);var savedRanks=db.Fractionranks.Where(r=>r.Fraction==8).ToList();
db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,1000).Update();db.Fractions.Where(f=>f.Id==8).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==8).Delete();db.Insert(new Fractionranks{Fraction=8,Rank=1,Name="Medic",Access=allow});db.Insert(new Fractionranks{Fraction=8,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=medic,Name="Heal_Medic",Id=8,Rank=1,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
var q=new EmsHealSnapshot{Patient=patient,Medic=medic,PatientName="Heal_Patient",MedicName="Heal_Medic",PatientLogin=patientLogin,MedicLogin=medicLogin,FractionId=8,Rank=1,
    DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now,OnDuty=true,Amount=50,Minimum=50,Maximum=500,Mode=EmsHealMode.Hospital};


var expected=new SurvivalSnapshot(42,72,59900,7);
db.Characters.Where(c=>c.Uuid==patient).Set(c=>c.Health,66).Set(c=>c.SurvivalHunger,expected.Hunger)
    .Set(c=>c.SurvivalThirst,expected.Thirst).Set(c=>c.SurvivalMs,expected.Milliseconds).Set(c=>c.SurvivalRevision,expected.Revision).Update();
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash(int id)=>db.Characters.Single(c=>c.Uuid==id).Money.Value;
Characters Row()=>db.Characters.Single(c=>c.Uuid==patient);
int Events()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor IN (@p,@m)",new DataParameter("p",patient),new DataParameter("m",medic));
int Delta(int actor,string id)=>db.Execute<int>("SELECT delta FROM regal_finance_events WHERE actor=@a AND source='ems-heal' AND operation_id=@id",new DataParameter("a",actor),new DataParameter("id",id));
bool Unchanged()=>Events()==0&&Cash(patient)==5000&&Cash(medic)==100&&Row().Health==66&&Row().SurvivalRevision==7&&
    Row().SurvivalHunger==42&&Row().SurvivalThirst==72&&Row().SurvivalMs==59900&&!db.GetTable<EmsHealReceipt>().Any(r=>r.Operation==token);
EmsHealStatus Heal(out EmsHealReceipt result,int cash=5000,int medicCash=100,int hp=40,SurvivalSnapshot? snapshot=null)=>
    EmsHealStore.Settle(db,q,op,cash,medicCash,snapshot??expected,hp,out result,FinanceLedgerStore.AppendEmsHeal);
try
{
    var intents=new EmsHealIntentStore();var oa=new object();var oc=new object();var os=new object();var pa=new object();var pc=new object();var ps=new object();var member=new object();var faction=new object();var vehicle=new object();var local=new object();
    var intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,null,null,now);
    Check(intent!=null&&intents.Take(patient,intent.Token,pa,pc,new object(),now)==null&&intents.Take(medic,intent.Token,pa,pc,ps,now)==null,"exact patient token/session");
    Check(intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,null,null,now)&&!intent.Matches(q,oa,oc,new object(),pa,pc,ps,member,faction,null,null,now),"exact medic session");
    q.Mode=EmsHealMode.Vehicle;q.VehicleModel=1171614426u;Check(!intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,local,now),"hospital quote cannot change to vehicle");
    q.Mode=EmsHealMode.Hospital;q.VehicleModel=0;
    Check(intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,null,null,now)==null&&intents.Take(patient,intent.Token,pa,pc,ps,now)==intent&&intents.Take(patient,intent.Token,pa,pc,ps,now)==null,"one live intent and single use");
    intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,null,null,now);Check(intents.Take(patient,intent.Token,pa,pc,ps,now.AddMinutes(2))==null,"heal offer expires");
    q.Mode=EmsHealMode.Vehicle;q.VehicleModel=1171614426u;
    Check(intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,null,now)==null,"missing vehicle local state rejected");
    intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,local,now);
    Check(intent!=null&&intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,local,now)&&!intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,new object(),local,now)&&!intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,vehicle,new object(),now),"exact vehicle and local identity required");
    intents.Take(patient,intent.Token,pa,pc,ps,now);q.Mode=EmsHealMode.Hospital;q.VehicleModel=0;
    q.OnDuty=false;Check(Heal(out _)==EmsHealStatus.Rejected&&Unchanged(),"off-duty medic rejected");q.OnDuty=true;
    q.Amount=501;Check(Heal(out _)==EmsHealStatus.Rejected&&Unchanged(),"high price rejected");q.Amount=50;
    Check(Heal(out _,cash:49)==EmsHealStatus.Rejected&&Unchanged(),"insufficient cash rejected");
    Check(Heal(out _,medicCash:int.MaxValue)==EmsHealStatus.Rejected&&Unchanged(),"medic cash overflow rejected");
    Check(Heal(out _,hp:0)==EmsHealStatus.Rejected&&Heal(out _,hp:100)==EmsHealStatus.Rejected&&Unchanged(),"dead and full HP cannot be charged");
    Check(Heal(out _,cash:4999)==EmsHealStatus.ReloadRequired&&Unchanged(),"stale wallet rejected");
    Check(Heal(out _,snapshot:new SurvivalSnapshot(42,72,59900,6))==EmsHealStatus.ReloadRequired&&Unchanged(),"stale survival revision rejected");
    Check(Heal(out _,snapshot:new SurvivalSnapshot(42,71,59900,7))==EmsHealStatus.ReloadRequired&&Unchanged(),"stale need state rejected");
    Check(Heal(out _,snapshot:new SurvivalSnapshot(42,72,59900,ulong.MaxValue))==EmsHealStatus.Rejected&&Unchanged(),"revision overflow rejected");
    q.PatientLogin=medicLogin;Check(Heal(out _)==EmsHealStatus.Rejected&&Unchanged(),"same account rejected");q.PatientLogin=patientLogin;
    db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,allow).Update();Check(Heal(out _)==EmsHealStatus.Rejected&&Unchanged(),"revoked medic cannot treat");db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,empty).Update();
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,allow).Update();
        var pending=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return EmsHealStore.Settle(waiting,q,op,5000,100,expected,40,out _,FinanceLedgerStore.AppendEmsHeal);});
        await Task.Delay(50);tx.Commit();
        Check(await pending==EmsHealStatus.Rejected&&Unchanged(),"concurrent medic revocation wins");db.Fracranks.Where(r=>r.Uuid==medic).Set(r=>r.@lock,empty).Update();
    }
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON ems_heal_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced heal receipt failure'; END IF; END");
    try{bool failed=false;try{Heal(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"receipt failure rolls back cash, health and revision");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={medic} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced medic event failure'; END IF; END");
    try{bool failed=false;try{Heal(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"second finance event failure rolls back cash health revision receipt and first event");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return EmsHealStore.Settle(conn,q,op,5000,100,expected,40,out _,FinanceLedgerStore.AppendEmsHeal);}catch(MySqlConnector.MySqlException){return EmsHealStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return EmsHealStatus.Rejected;}})));
    Check(race.Count(x=>x==EmsHealStatus.Applied)==1&&Cash(patient)==4950&&Cash(medic)==150&&Row().Health==100&&Row().SurvivalRevision==8&&Row().SurvivalHunger==42&&Row().SurvivalThirst==72&&Row().SurvivalMs==59900,"one conserved cash/HP transaction, exact need state retained");
    var receipt=db.GetTable<EmsHealReceipt>().Single(r=>r.Operation==token);
    Check(Events()==2&&Delta(patient,token)==-50&&Delta(medic,token)==50,"one exact patient expense and medic gross receipt");
    Check(receipt.NativeHealthBefore==40&&receipt.PersistedHealthBefore==66&&!receipt.Published,"native vs older persisted HP recorded, publication pending");
    var recovered=new SurvivalSnapshot(42,72,59900,8);
    Check(EmsHealStore.Settle(db,q,Guid.NewGuid(),4950,150,recovered,30,out _,FinanceLedgerStore.AppendEmsHeal)==EmsHealStatus.Rejected,"pending native receipt blocks another service");
    var oldRevision=expected.Revision;
    db.Characters.Where(c=>c.Uuid==patient).Set(c=>c.Health,c=>c.SurvivalRevision==oldRevision?40:c.Health).Update();
    Check(Row().Health==100,"old ordinary save cannot overwrite paid HP");
    Check(EmsHealStore.MarkPublished(db,receipt)&&!EmsHealStore.MarkPublished(db,receipt),"exact native publication acknowledged once");
    Check(Events()==2&&Delta(patient,token)==-50&&Delta(medic,token)==50,"native acknowledgement never writes money twice");
    db.Characters.Where(c=>c.Uuid==patient).Set(c=>c.Health,24).Update();
    Check(EmsHealStore.Settle(db,q,op,4950,150,recovered,24,out _,FinanceLedgerStore.AppendEmsHeal)==EmsHealStatus.Rejected&&Row().Health==24,"old receipt cannot replay after later damage");
    Check(Events()==2,"replayed old receipt records no new events");
    q.Amount=500;q.Mode=EmsHealMode.Vehicle;q.VehicleModel=1171614426u;
    var nextOp=Guid.NewGuid();
    // Two independent writers start from the same authoritative survival state.
    var healTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");return EmsHealStore.Settle(conn,q,nextOp,4950,150,recovered,24,out _,FinanceLedgerStore.AppendEmsHeal);});
    var needsTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");return SurvivalStore.Advance(conn,patientLogin,patient,recovered,1000,2,2,true,24,out _);});
    await Task.WhenAll(healTask,needsTask);
    bool paid=healTask.Result==EmsHealStatus.Applied;
    Check(paid!=(needsTask.Result==SurvivalStoreStatus.Applied)&&Row().SurvivalRevision==9,"concurrent survival and paid heal cannot overwrite same revision");
    if(!paid)
    {
        var row=Row();var newer=new SurvivalSnapshot(row.SurvivalHunger,row.SurvivalThirst,row.SurvivalMs,row.SurvivalRevision);
        Check(EmsHealStore.Settle(db,q,Guid.NewGuid(),4950,150,newer,24,out receipt,FinanceLedgerStore.AppendEmsHeal)==EmsHealStatus.Applied,"fresh revision permits new consent after previous race");
    }
    else {receipt=db.GetTable<EmsHealReceipt>().Single(r=>r.Operation==nextOp.ToString("N"));Check(receipt.RevisionAfter==9,"winning treatment receipt has exact revision");}
    Check(Row().Health==100&&Cash(patient)==4450&&Cash(medic)==650&&receipt.Amount==500&&receipt.Mode==2,"max-price treatment and durable reconnect health");
    Check(Events()==4&&Delta(patient,receipt.Operation)==-500&&Delta(medic,receipt.Operation)==500,"vehicle treatment has exact second pair of finance events");
    Check(EmsHealStore.MarkPublished(db,receipt),"second exact native publication");
    Console.WriteLine($"{checks} EMS heal checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Execute("DELETE FROM regal_finance_events WHERE actor IN (@p,@m)",new DataParameter("p",patient),new DataParameter("m",medic));db.GetTable<EmsHealReceipt>().Where(r=>r.Patient==patient).Delete();
    db.Fracranks.Where(r=>r.Uuid==medic).Delete();db.Fractionranks.Where(r=>r.Fraction==8).Delete();foreach(var rank in savedRanks)db.Insert(rank);
    db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,city.Money).Update();db.Fractions.Where(f=>f.Id==8).Set(f=>f.Departments,issuer.Departments).Update();
    db.Accounts.Where(a=>a.Login==patientLogin||a.Login==medicLogin).Delete();db.Characters.Where(c=>c.Uuid==patient||c.Uuid==medic).Delete();
}
sealed record ZoneFixture(double X,double Y,double Z,uint Dimension,bool Inside);
