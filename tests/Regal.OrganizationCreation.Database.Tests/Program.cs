using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(OrganizationCreationStore.ValidName("Regal 123")&&OrganizationCreationStore.ValidName("Семья_Тест-1")&&!OrganizationCreationStore.ValidName("  ")&&!OrganizationCreationStore.ValidName("ABC\nDEF")&&!OrganizationCreationStore.ValidName("<test>"),"existing create-name alphabet, bounds and single-line safety");
Check(OrganizationCreationStore.TryPrice(250000,250000,out int after)&&after==0&&OrganizationCreationStore.TryPrice(0,10,out after)&&after==10&&!OrganizationCreationStore.TryPrice(-1,100,out _),"exact configured price, no negative credit");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="OCN"+Guid.NewGuid().ToString("N")[..8];int[] actors=new int[2];string[] logins=new string[2],names=new string[2];
for(int i=0;i<2;i++)
{
    string first=tag+i;logins[i]=first+"user";names[i]=first+"_User";
    db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl,warns) VALUES (@first,'User',1000,42,'','[]',0,0,0)",new DataParameter("first",first));
    actors[i]=db.Execute<int>("SELECT LAST_INSERT_ID()");db.Insert(new Accounts{Login=logins[i],Email=logins[i]+"@example.invalid",Password="test",Hwid=first,Ip="127.0.0.1",Socialclub=first,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actors[i],Character2=-1,Character3=-2,Characters=$"[{actors[i]},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
}
string orgName=tag+" Family",ranks=OrgVehicleGovSaleStore.DefaultRanksJson(),fault=tag+"_fail";
int inactive=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actors[0]+100,Name=orgName.ToUpperInvariant()+" ",Status=0});
OrganizationCreationSnapshot Scope(int i)=>new OrganizationCreationSnapshot{Quote=new OrganizationCreationQuote{Actor=actors[i],Login=logins[i],Name=names[i],Price=300,AdminLevel=0,Warns=0,DimensionBase=500000},OrganizationName=i==0?orgName:orgName.ToLowerInvariant(),Crime=i==0,Cash=1000,Ranks=ranks};
var s=Scope(0);var q=s.Quote;Guid op=Guid.NewGuid();string token=op.ToString("N");
bool Unchanged()=>db.Characters.Single(c=>c.Uuid==actors[0]).Money==1000&&!db.Orgranks.Any(m=>m.Uuid==actors[0])&&!db.Organizations.Any(o=>o.OwnerUUID==actors[0]&&o.Status==1)&&!db.GetTable<OrganizationCreationReceipt>().Any(r=>r.Operation==token);
OrganizationCreationReceipt Create()=>OrganizationCreationStore.Create(db,s,op,now);
try
{
    Check(OrganizationCreationStore.Valid(q)&&Unchanged(),"exact actor and inactive same-name fixture");
    var intents=new OrganizationCreationIntentStore();var p=new object();var a=new object();var c=new object();var session=new object();var npc=new object();var shape=new object();
    var intent=intents.Issue(q,p,a,c,session,npc,shape,now);
    Check(intent!=null&&intent.Matches(q,p,a,c,session,npc,shape,now)&&!intent.Matches(q,p,a,c,session,npc,new object(),now),"exact NPC and registered shape bound");q.Price++;Check(!intent.Matches(q,p,a,c,session,npc,shape,now),"price change invalidates offer");q.Price--;
    Check(intents.Take(q.Actor,intent.Token,p,a,c,new object(),now)==null&&intents.Take(q.Actor,intent.Token,p,a,c,session,now)==intent&&intents.Take(q.Actor,intent.Token,p,a,c,session,now)==null,"exact session single use");
    intent=intents.Issue(q,p,a,c,session,npc,shape,now);Check(intents.Take(q.Actor,intent.Token,p,a,c,session,now.AddMinutes(2))==null,"offer expiry");
    q.Login+="X";Check(Create()==null&&Unchanged(),"foreign account rejected");q.Login=logins[0];
    s.Cash--;Check(Create()==null&&Unchanged(),"stale wallet snapshot");s.Cash++;
    db.Characters.Where(c=>c.Uuid==actors[0]).Set(c=>c.Warns,1).Update();Check(Create()==null&&Unchanged(),"persisted warning blocks even stale runtime quote");db.Characters.Where(c=>c.Uuid==actors[0]).Set(c=>c.Warns,0).Update();
    db.Characters.Where(c=>c.Uuid==actors[0]).Set(c=>c.Adminlvl,1).Update();Check(Create()==null&&Unchanged(),"persisted prohibited admin role blocks");db.Characters.Where(c=>c.Uuid==actors[0]).Set(c=>c.Adminlvl,0).Update();
    db.Orgranks.Insert(()=>new Orgranks{Uuid=actors[0],Name=names[0],Id=inactive,Rank=0});Check(Create()==null&&db.Characters.Single(c=>c.Uuid==actors[0]).Money==1000,"existing membership blocks purchase");db.Orgranks.Where(m=>m.Uuid==actors[0]).Delete();
    int orphan=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actors[0],Name=tag+" Orphan",Status=1});try{Check(Create()==null&&db.Characters.Single(c=>c.Uuid==actors[0]).Money==1000,"active orphan ownership also prevents second acquisition");}finally{db.Organizations.Where(o=>o.Organization==orphan).Delete();}
    s.Ranks="{}";Check(Create()==null&&Unchanged(),"arbitrary owner role defaults rejected");s.Ranks=ranks;
    db.Organizations.Where(o=>o.Organization==inactive).Set(o=>o.Status,(sbyte?)1).Update();Check(Create()==null&&Unchanged(),"active case/space-equivalent existing name blocks purchase");db.Organizations.Where(o=>o.Organization==inactive).Set(o=>o.Status,(sbyte?)0).Update();
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON orgranks FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test membership failure'");
    try{bool failed=false;try{Create();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"membership insertion failure rolls back new organization and preserves cash");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON organization_creation_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test failure'");
    try{bool failed=false;try{Create();}catch(Exception){failed=true;}Check(failed&&Unchanged(),"forced receipt failure rolls back cash, organization and owner membership");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    var scopes=new[]{s,Scope(1)};using var start=new ManualResetEventSlim();var ops=new[]{op,Guid.NewGuid()};var tasks=scopes.Select((sc,i)=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return OrganizationCreationStore.Create(conn,sc,ops[i],now);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
    Check(results.Count(x=>x!=null)==1,"independent simultaneous buyers of same canonical active name yield one winner; inactive reuse preserved");
    int winner=results[0]!=null?0:1,loser=1-winner;var receipt=results[winner];
    var ownerRow=db.Organizations.Single(o=>o.Organization==receipt.OrgId);var member=db.Orgranks.Single(m=>m.Uuid==actors[winner]);
    Check(ownerRow.OwnerUUID==actors[winner]&&ownerRow.Name==scopes[winner].OrganizationName&&ownerRow.CrimeOptions==(scopes[winner].Crime?1:0)&&ownerRow.Money==0&&ownerRow.Mats==0&&ownerRow.Drugs==0&&ownerRow.MedKits==0&&ownerRow.Status==1&&ownerRow.IsOpen==0&&member.Id==receipt.OrgId&&member.Rank==2&&member.DepartmentId==0&&member.Access=="[]"&&
        db.Characters.Single(c=>c.Uuid==actors[winner]).Money==700&&db.Characters.Single(c=>c.Uuid==actors[winner]).Earnedmoney==42&&db.Characters.Single(c=>c.Uuid==actors[loser]).Money==1000&&!db.Orgranks.Any(m=>m.Uuid==actors[loser]),"one durable paid owner rank2 grant and exact zero defaults; losing actor untouched");
    Check(OrganizationCreationStore.HasPending(db,actors[winner],receipt.OrgId)&&OrganizationCreationStore.Create(db,Scope(winner),Guid.NewGuid(),now)==null,"pending actor and owner role prevent repeat");
    receipt.Price++;Check(!OrganizationCreationStore.MarkPublished(db,receipt),"mismatched receipt denied");receipt.Price--;
    receipt.Founded=receipt.Founded.AddSeconds(1);Check(!OrganizationCreationStore.MarkPublished(db,receipt),"stale founding timestamp ACK rejected");receipt.Founded=receipt.Founded.AddSeconds(-1);
    db.Organizations.Where(o=>o.Organization==receipt.OrgId).Set(o=>o.Mats,1).Update();Check(!OrganizationCreationStore.Reconcile(db,receipt),"startup altered default resources cannot be acknowledged");db.Organizations.Where(o=>o.Organization==receipt.OrgId).Set(o=>o.Mats,0).Update();
    db.Orgranks.Where(m=>m.Uuid==actors[winner]).Set(m=>m.Rank,1).Update();Check(!OrganizationCreationStore.Reconcile(db,receipt),"startup divergent exact membership not acknowledged");db.Orgranks.Where(m=>m.Uuid==actors[winner]).Set(m=>m.Rank,2).Update();
    Check(OrganizationCreationStore.Reconcile(db,receipt)&&!OrganizationCreationStore.Reconcile(db,receipt)&&!OrganizationCreationStore.HasPending(db,actors[winner],receipt.OrgId),"startup exact durable proof without replay");
    Check(OrganizationCreationStore.Create(db,Scope(winner),ops[winner],now)==null,"old purchase replay denied");
    var free1=Scope(loser);free1.Quote.Price=0;free1.OrganizationName=tag+" Free1";var free2=Scope(loser);free2.Quote.Price=0;free2.OrganizationName=tag+" Free2";
    using var startFree=new ManualResetEventSlim();var freeTasks=new[]{free1,free2}.Select(f=>Task.Run(()=>{using var conn=new ServerBD("MainDB");startFree.Wait();return OrganizationCreationStore.Create(conn,f,Guid.NewGuid(),now);})).ToArray();startFree.Set();var freeResults=await Task.WhenAll(freeTasks);
    Check(freeResults.Count(x=>x!=null)==1&&db.Orgranks.Count(m=>m.Uuid==actors[loser])==1,"same actor concurrent distinct name requests still create one membership");
    var freeReceipt=freeResults.Single(x=>x!=null);
    Check(freeReceipt!=null&&db.Characters.Single(c=>c.Uuid==actors[loser]).Money==1000&&OrganizationCreationStore.MarkPublished(db,freeReceipt),"explicit actual zero configuration does not mint virtual cash");
    Console.WriteLine($"{checks} organization creation checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");db.GetTable<OrganizationCreationReceipt>().Where(r=>actors.Contains(r.Actor)).Delete();db.Orgranks.Where(m=>actors.Contains(m.Uuid)).Delete();db.Organizations.Where(o=>actors.Contains(o.OwnerUUID)||o.Organization==inactive).Delete();db.Accounts.Where(a=>logins.Contains(a.Login)).Delete();db.Characters.Where(c=>actors.Contains(c.Uuid)).Delete();
}
