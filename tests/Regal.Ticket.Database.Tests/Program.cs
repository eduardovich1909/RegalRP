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
var tag="ticket_"+Guid.NewGuid().ToString("N")[..12];var now=DateTime.Now;int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
int accessId=(int)RankToAccess.Ticket;string allow=JsonSerializer.Serialize(new[]{accessId}),empty="[]";
string ranks="{\"1\":"+allow+",\"2\":[]}";
string deps="{\"1\":{\"Name\":\"Dept\",\"Ranks\":{\"1\":{\"Name\":\"Allow\",\"Access\":"+allow+",\"Lock\":"+allow+"},\"2\":{\"Name\":\"Deny\",\"Access\":[],\"Lock\":"+allow+"}}}}";
var role=new TicketPaymentSnapshot{FractionId=7,Rank=2,DepartmentId=1,DepartmentRank=2,Access=empty,Lock=allow,RankAccess=ranks,Departments=deps};
Check(TicketPaymentStore.CanGrant(role),"ticket police leader default precedes personal denial");
role.Rank=1;Check(!TicketPaymentStore.CanGrant(role),"ticket personal denial precedes department");role.Access=allow;Check(TicketPaymentStore.CanGrant(role),"ticket personal grant precedes denial");
role.Access=empty;role.Lock=empty;role.DepartmentRank=1;Check(TicketPaymentStore.CanGrant(role),"ticket department grant precedes denial");role.DepartmentRank=2;Check(!TicketPaymentStore.CanGrant(role),"ticket department deny precedes rank");
role.DepartmentId=0;Check(TicketPaymentStore.CanGrant(role),"ticket faction rank fallback");role.RankAccess="{\"1\":"+allow+",\"1\":[]}";Check(!TicketPaymentStore.CanGrant(role),"ticket malformed duplicate role rejected");
Check(TicketPaymentStore.Split(501,out int officerFee,out int cityCredit)&&officerFee==200&&cityCredit==301&&officerFee+cityCredit==501,"ticket conserved integer 40/60 split");
Check(TicketPaymentStore.Split(3,out officerFee,out cityCredit)&&officerFee==1&&cityCredit==2&&!TicketPaymentStore.Split(0,out _,out _),"small ticket conserved and zero rejected");
using var db=new ServerBD("MainDB");
Check(FinanceLedgerStore.ConfigureCapture(db),"ticket finance schema available");
bool Capture(ServerBD conn,TicketPaymentReceipt r)=>FinanceLedgerStore.AppendTicket(conn,r.Payer,r.Officer,r.Operation,r.Amount,r.OfficerFee);
(long earned,long spent) Totals(int actor)=>FinanceLedgerStore.ReadCaptured(db,actor,DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(1));
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Ticket','Payer',1000,'','[]',0)");int payer=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Ticket','Officer',100,'','[]',0)");int officer=db.Execute<int>("SELECT LAST_INSERT_ID()");
Accounts NewAccount(string login,int uuid)=>new(){Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
string payerLogin=tag+"_payer",officerLogin=tag+"_officer";db.Insert(NewAccount(payerLogin,payer));db.Insert(NewAccount(officerLogin,officer));
int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder="Ticket_Payer",Balance=2000});db.Characters.Where(c=>c.Uuid==payer).Set(c=>c.Bank,bank).Update();
var city=db.Fractions.Single(f=>f.Id==6);var issuer=db.Fractions.Single(f=>f.Id==7);var savedRanks=db.Fractionranks.Where(r=>r.Fraction==7).ToList();
db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,1000).Update();db.Fractions.Where(f=>f.Id==7).Set(f=>f.Departments,deps).Update();
db.Fractionranks.Where(r=>r.Fraction==7).Delete();db.Insert(new Fractionranks{Fraction=7,Rank=1,Name="Officer",Access=allow});db.Insert(new Fractionranks{Fraction=7,Rank=2,Name="Leader",Access=empty});
db.Insert(new Fracranks{Uuid=officer,Name="Ticket_Officer",Id=7,Rank=1,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
var q=new TicketPaymentSnapshot{Payer=payer,Officer=officer,PayerName="Ticket_Payer",OfficerName="Ticket_Officer",PayerLogin=payerLogin,OfficerLogin=officerLogin,FractionId=7,Rank=1,
    DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=deps,Joined=now,OnDuty=true,Amount=501,Limit=1500,Reason="Игровое нарушение"};
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_fail";
int Cash(int id)=>db.Characters.Single(c=>c.Uuid==id).Money.Value;
int City()=>db.Fractions.Single(f=>f.Id==6).Money;
int BankCash()=>db.Money.Single(m=>m.Id==bank).Balance;
bool Unchanged()=>Cash(payer)==1000&&Cash(officer)==100&&City()==1000&&BankCash()==2000&&!db.GetTable<TicketPaymentReceipt>().Any(r=>r.Operation==token);
TicketPaymentStatus Sell(out TicketPaymentReceipt result,int cash=1000,int treasury=1000)=>TicketPaymentStore.Settle(db,q,op,cash,100,0,0,treasury,1100,out result,Capture);
try
{
    var intents=new TicketPaymentIntentStore();var oa=new object();var oc=new object();var os=new object();var pa=new object();var pc=new object();var ps=new object();var member=new object();var faction=new object();
    var intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now);
    Check(intent!=null&&intents.Take(payer,intent.Token,pa,pc,new object(),now)==null&&intents.Take(officer,intent.Token,pa,pc,ps,now)==null,"ticket exact payer token/session cannot be stolen");
    Check(intent.Matches(q,oa,oc,os,pa,pc,ps,member,faction,now)&&!intent.Matches(q,oa,oc,new object(),pa,pc,ps,member,faction,now),"ticket exact issuer session");
    Check(intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now)==null&&intents.Take(payer,intent.Token,pa,pc,ps,now)==intent&&intents.Take(payer,intent.Token,pa,pc,ps,now)==null,"ticket one live intent and single use");
    intent=intents.Issue(q,oa,oc,os,pa,pc,ps,member,faction,now);Check(intents.Take(payer,intent.Token,pa,pc,ps,now.AddMinutes(2))==null,"ticket token expires");
    q.OnDuty=false;Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"off-duty government issuer rejected");q.OnDuty=true;
    q.FractionId=6;q.Rank=2;q.Court=false;Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"city issuer requires actual court");q.FractionId=7;q.Rank=1;
    Check(TicketPaymentStore.Settle(db,q,op,1000,int.MaxValue,0,0,1000,1100,out _,Capture)==TicketPaymentStatus.Rejected&&Unchanged(),"officer cash overflow cannot charge payer");
    q.Amount=1501;Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"ticket limit rechecked");q.Amount=501;
    q.Reason="";Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"empty ticket reason rejected");q.Reason="a\nb";Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"control characters rejected in ticket reason");q.Reason="Игровое нарушение";
    q.OfficerLogin=payerLogin;Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"same account cannot issue payable ticket");q.OfficerLogin=officerLogin;
    Check(Sell(out _,cash:999)==TicketPaymentStatus.ReloadRequired&&Unchanged(),"stale wallet rejected");
    Check(Sell(out _,treasury:999)==TicketPaymentStatus.TreasuryConflict&&Unchanged(),"stale city treasury rejected");
    db.Fracranks.Where(r=>r.Uuid==officer).Set(r=>r.@lock,allow).Update();Check(Sell(out _)==TicketPaymentStatus.Rejected&&Unchanged(),"revoked issuer cannot charge");db.Fracranks.Where(r=>r.Uuid==officer).Set(r=>r.@lock,empty).Update();
    using(var revoke=new ServerBD("MainDB"))
    {
        using var tx=revoke.BeginTransaction();revoke.Fracranks.Where(r=>r.Uuid==officer).Set(r=>r.@lock,allow).Update();
        var pending=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return TicketPaymentStore.Settle(waiting,q,op,1000,100,0,0,1000,1100,out _,Capture);});
        await Task.Delay(50);tx.Commit();
        Check(await pending==TicketPaymentStatus.Rejected&&Unchanged(),"concurrent issuer revocation wins before old payment");
        db.Fracranks.Where(r=>r.Uuid==officer).Set(r=>r.@lock,empty).Update();
    }
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON ticket_payment_receipts FOR EACH ROW BEGIN IF NEW.operation='{token}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ticket receipt failure'; END IF; END");
    try{bool failed=false;try{Sell(out _);}catch(Exception){failed=true;}Check(failed&&Unchanged(),"ticket receipt failure rolls back cash, officer and treasury");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return TicketPaymentStore.Settle(conn,q,op,1000,100,0,0,1000,1100,out _,Capture);}catch(MySqlConnector.MySqlException){return TicketPaymentStatus.Rejected;}catch(MySql.Data.MySqlClient.MySqlException){return TicketPaymentStatus.Rejected;}})));
    Check(race.Count(x=>x==TicketPaymentStatus.Applied)==1&&Cash(payer)==499&&Cash(officer)==300&&City()==1401&&BankCash()==2000,"ticket concurrent cash payment commits one conserved settlement");
    Check(Totals(payer)==(0L,501L)&&Totals(officer)==(200L,0L),"cash fine and officer commission recorded exactly once");
    Check(TicketPaymentStore.Settle(db,q,op,499,300,bank,2000,1401,1401,out _,Capture)==TicketPaymentStatus.Rejected,"old receipt cannot charge again from bank");
    q.Amount=601;Guid bankOp=Guid.NewGuid();
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,300,0,0,1401,1401,out _,Capture)==TicketPaymentStatus.Rejected,"insufficient cash needs whole exact bank authorization");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,"Other_Player").Update();
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,2000,1401,1401,out _,Capture)==TicketPaymentStatus.Rejected&&BankCash()==2000,"foreign bank cannot pay ticket");db.Money.Where(m=>m.Id==bank).Set(m=>m.Holder,"Ticket_Payer").Update();
    int? officerBank=db.Characters.Single(c=>c.Uuid==officer).Bank;
    db.Characters.Where(c=>c.Uuid==officer).Set(c=>c.Bank,bank).Update();
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,2000,1401,1401,out _,Capture)==TicketPaymentStatus.Rejected&&BankCash()==2000,"ambiguous shared bank cannot pay ticket");
    db.Characters.Where(c=>c.Uuid==officer).Set(c=>c.Bank,officerBank).Update();
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,1999,1401,1401,out _,Capture)==TicketPaymentStatus.ReloadRequired,"stale bank snapshot rejected");
    db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={officer} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced officer event failure'; END IF; END");
    try{bool failed=false;try{TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,2000,1401,1401,out _,Capture);}catch(Exception){failed=true;}
        Check(failed&&BankCash()==2000&&Cash(payer)==499&&Cash(officer)==300&&City()==1401&&Totals(payer)==(0L,501L)&&Totals(officer)==(200L,0L)&&!db.GetTable<TicketPaymentReceipt>().Any(r=>r.Operation==bankOp.ToString("N")),"officer event failure rolls back fine, treasury, receipt and payer event");}
    finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    string bankToken=bankOp.ToString("N");db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON ticket_payment_receipts FOR EACH ROW BEGIN IF NEW.operation='{bankToken}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced bank ticket failure'; END IF; END");
    try{bool failed=false;try{TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,2000,1401,1401,out _,Capture);}catch(Exception){failed=true;}Check(failed&&BankCash()==2000&&Cash(payer)==499&&Cash(officer)==300&&City()==1401,"bank ticket receipt rollback restores all accounts");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,300,bank,2000,1401,1411,out var bankReceipt,Capture)==TicketPaymentStatus.Applied&&bankReceipt.FromBank&&bankReceipt.BankAfter==1399&&BankCash()==1399&&Cash(payer)==499&&Cash(officer)==540&&City()==1772,"whole bank debit conserves split and pending treasury without draining cash");
    Check(Totals(payer)==(0L,1102L)&&Totals(officer)==(440L,0L),"bank fine captures full debit, only actual officer commission");
    Check(TicketPaymentStore.Settle(db,q,bankOp,499,540,bank,1399,1772,1772,out _,Capture)==TicketPaymentStatus.Rejected&&Totals(payer)==(0L,1102L)&&Totals(officer)==(440L,0L),"fine retry cannot duplicate either finance event");
    Console.WriteLine($"{checks} ticket payment checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Execute("DELETE FROM regal_finance_events WHERE actor=@p OR actor=@o",new DataParameter("p",payer),new DataParameter("o",officer));db.GetTable<TicketPaymentReceipt>().Where(r=>r.Payer==payer).Delete();db.Fracranks.Where(r=>r.Uuid==officer).Delete();db.Fractionranks.Where(r=>r.Fraction==7).Delete();foreach(var rank in savedRanks)db.Insert(rank);
    db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,city.Money).Update();db.Fractions.Where(f=>f.Id==7).Set(f=>f.Departments,issuer.Departments).Update();
    db.Money.Where(m=>m.Id==bank).Delete();db.Accounts.Where(a=>a.Login==payerLogin||a.Login==officerLogin).Delete();db.Characters.Where(c=>c.Uuid==payer||c.Uuid==officer).Delete();
}
