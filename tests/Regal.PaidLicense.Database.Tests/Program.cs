using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
using System.Text.Json;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
var tag="paidlic_"+Guid.NewGuid().ToString("N")[..12];
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
int gun=(int)RankToAccess.GiveGunLic,pm=(int)RankToAccess.GivePmLic;
string both=JsonSerializer.Serialize(new[]{gun,pm}),gunOnly=JsonSerializer.Serialize(new[]{gun}),empty="[]";
string ranks="{\"1\":"+both+",\"2\":[]}";
string departments="{\"1\":{\"Name\":\"Dept\",\"Ranks\":{\"1\":{\"Name\":\"Allow\",\"Access\":"+gunOnly+",\"Lock\":"+gunOnly+"},\"2\":{\"Name\":\"Deny\",\"Access\":[],\"Lock\":"+gunOnly+"}}}}";
var role=new PaidLicenseSnapshot{Kind=PaidLicenseKind.Gun,FractionId=9,SellerRank=2,DepartmentId=1,DepartmentRank=2,Access=empty,Lock=gunOnly,RankAccess=ranks,Departments=departments};
Check(PaidLicenseStore.CanGrant(role),"configured FIB leader default precedes personal denial");
role.SellerRank=1;role.Access=gunOnly;Check(PaidLicenseStore.CanGrant(role),"personal allow precedes deny");role.Access=empty;
Check(!PaidLicenseStore.CanGrant(role),"personal denial precedes department");role.Lock=empty;role.DepartmentRank=1;
Check(PaidLicenseStore.CanGrant(role),"department allow precedes department denial");role.DepartmentRank=2;
Check(!PaidLicenseStore.CanGrant(role),"department denial precedes rank allowance");role.DepartmentId=0;Check(PaidLicenseStore.CanGrant(role),"rank permission fallback");
role.RankAccess="{\"1\":"+both+",\"1\":[]}";Check(!PaidLicenseStore.CanGrant(role),"duplicate rank snapshot fails closed");role.RankAccess=ranks;
role.Kind=PaidLicenseKind.Paramedic;role.FractionId=8;role.SellerRank=2;Check(PaidLicenseStore.CanGrant(role),"configured EMS leader default");
Check(PaidLicenseStore.Split(2501,out int commission,out int credit)&&commission==125&&credit==2376&&commission+credit==2501,"integer split conserves total");
Check(!PaidLicenseStore.Split(0,out _,out _),"zero price rejected");
using var db=new ServerBD("MainDB");
var baseline=Enumerable.Repeat(false,9).ToList();
string licenses=JsonSerializer.Serialize(baseline);
db.Execute("INSERT INTO characters(firstname,lastname,money,lvl,exp,licenses,SelectedQuest,biz,demorgan) VALUES ('Lic','Seller',100,20,0,@lic,'','[]',0)",new DataParameter("lic",licenses));
int seller=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Execute("INSERT INTO characters(firstname,lastname,money,lvl,exp,licenses,SelectedQuest,biz,demorgan) VALUES ('Lic','Buyer',10000,10,0,@lic,'','[]',0)",new DataParameter("lic",licenses));
int buyer=db.Execute<int>("SELECT LAST_INSERT_ID()");
var now=DateTime.Now;
Accounts NewAccount(string login,int uuid)=>new(){Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,
    Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",
    SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
string sellerLogin=tag+"_s",buyerLogin=tag+"_b";db.Insert(NewAccount(sellerLogin,seller));db.Insert(NewAccount(buyerLogin,buyer));
// Preserve actual seeded faction data in this disposable schema; choose explicit dedicated actor and role row snapshots.
var city=db.Fractions.SingleOrDefault(f=>f.Id==6);
var sellerFaction=db.Fractions.SingleOrDefault(f=>f.Id==9);
var savedRanks=db.Fractionranks.Where(r=>r.Fraction==9).ToArray();
if(city==null)db.Insert(new Database.Fractions{Id=6,Money=1000,Clothingsets="",Weapons="[]",Departments="{}",TasksData="[]",Discord=""});
else db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,1000).Update();
if(sellerFaction==null)db.Insert(new Database.Fractions{Id=9,Money=0,Clothingsets="",Weapons="[]",Departments=departments,TasksData="[]",Discord=""});
else db.Fractions.Where(f=>f.Id==9).Set(f=>f.Departments,departments).Update();
db.Fractionranks.Where(r=>r.Fraction==9).Delete();
db.Insert(new Fractionranks{Fraction=9,Rank=1,Name="Issuer",Payday=0,Access=both});
db.Insert(new Fractionranks{Fraction=9,Rank=2,Name="Leader",Payday=0,Access=empty});
var member=new Fracranks{Uuid=seller,Name="Lic_Seller",Id=9,Rank=1,Date=now,Avatar="",DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,LastLoginDate=now,Time="{}",Tasks="[]"};
db.Insert(member);
var quote=new PaidLicenseSnapshot{Kind=PaidLicenseKind.Gun,Buyer=buyer,Seller=seller,BuyerName="Lic_Buyer",SellerName="Lic_Seller",BuyerLogin=buyerLogin,SellerLogin=sellerLogin,
    FractionId=9,SellerRank=1,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,RankAccess=ranks,Departments=departments,Joined=now,
    OnDuty=true,Price=2501,MinPrice=2500,MaxPrice=5000};
var op=Guid.NewGuid();
string receipt=op.ToString("N"),trigger=tag+"_receipt";
PaidLicenseStatus Sell(out PaidLicenseResult result,int buyerCash=10000,int sellerCash=100,int persistedTreasury=1000,int currentTreasury=1100,List<bool> live=null)=>
    PaidLicenseStore.Commit(db,quote,op,buyerCash,sellerCash,persistedTreasury,currentTreasury,baseline,live??baseline,out result);
bool Unchanged()=>db.Characters.Single(c=>c.Uuid==buyer).Money==10000&&db.Characters.Single(c=>c.Uuid==seller).Money==100&&
    db.Fractions.Single(f=>f.Id==6).Money==1000&&!db.GetTable<PaidLicenseReceipt>().Any(r=>r.Operation==receipt);
try
{
    var intents=new PaidLicenseIntentStore();
    var sa=new object();var sc=new object();var ss=new object();var ba=new object();var bc=new object();var bs=new object();var sm=new object();var sf=new object();
    var intent=intents.Issue(quote,sa,sc,ss,ba,bc,bs,sm,sf,now);
    Check(intent!=null&&intents.Take(buyer,intent.Token,ba,bc,new object(),now)==null&&intents.Take(seller,intent.Token,ba,bc,bs,now)==null,"exact buyer actor and token bound");
    Check(intent.Matches(quote,sa,sc,ss,ba,bc,bs,sm,sf,now)&&!intent.Matches(quote,sa,sc,new object(),ba,bc,bs,sm,sf,now),"seller session bound");
    Check(intents.Issue(quote,sa,sc,ss,ba,bc,bs,sm,sf,now)==null,"cannot overwrite another live offer");
    Check(intents.Take(buyer,intent.Token,ba,bc,bs,now)==intent&&intents.Take(buyer,intent.Token,ba,bc,bs,now)==null,"single use");
    intent=intents.Issue(quote,sa,sc,ss,ba,bc,bs,sm,sf,now);Check(intents.Take(buyer,intent.Token,ba,bc,bs,now.AddMinutes(2))==null,"expiry");
    quote.OnDuty=false;Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"government duty required");quote.OnDuty=true;
    quote.Price=2499;Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"price below current range rejected");quote.Price=2501;
    quote.SellerLogin=buyerLogin;Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"same account denied");quote.SellerLogin=sellerLogin;
    Check(Sell(out _,buyerCash:9999)==PaidLicenseStatus.ReloadRequired&&Unchanged(),"stale wallet snapshot fails closed");
    Check(Sell(out _,persistedTreasury:999)==PaidLicenseStatus.TreasuryConflict&&Unchanged(),"stale city baseline fails closed");
    db.Fracranks.Where(r=>r.Uuid==seller).Set(r=>r.@lock,gunOnly).Update();Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"persisted seller revocation rejects");db.Fracranks.Where(r=>r.Uuid==seller).Set(r=>r.@lock,empty).Update();
    using(var revokeDb=new ServerBD("MainDB"))
    {
        using var tx=revokeDb.BeginTransaction();
        revokeDb.Fracranks.Where(r=>r.Uuid==seller).Set(r=>r.@lock,gunOnly).Update();
        var pendingRevoke=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return PaidLicenseStore.Commit(waiting,quote,op,10000,100,1000,1100,baseline,baseline,out _);});
        await Task.Delay(50);tx.Commit();
        Check(await pendingRevoke==PaidLicenseStatus.Rejected&&Unchanged(),"concurrent persisted issuer revoke wins before settlement");
        db.Fracranks.Where(r=>r.Uuid==seller).Set(r=>r.@lock,empty).Update();
        Check(db.Fracranks.Single(r=>r.Uuid==seller).@lock==empty,"exact issuer fixture restored");
    }

    db.Fractionranks.Where(r=>r.Fraction==9&&r.Rank==1).Set(r=>r.Access,empty).Update();Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"rank access changed rejects");db.Fractionranks.Where(r=>r.Fraction==9&&r.Rank==1).Set(r=>r.Access,both).Update();
    db.Fractions.Where(f=>f.Id==9).Set(f=>f.Departments,"{}").Update();Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"department access changed rejects");db.Fractions.Where(f=>f.Id==9).Set(f=>f.Departments,departments).Update();
    var live=baseline.ToList();live[6]=true;Check(Sell(out _,live:live)==PaidLicenseStatus.Rejected&&Unchanged(),"already licensed runtime refuses");
    live=baseline.ToList();live[6]=true;db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Licenses,JsonSerializer.Serialize(live)).Update();
    Check(Sell(out _)==PaidLicenseStatus.LicenseConflict&&Unchanged(),"new persisted license cannot be repurchased");db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Licenses,licenses).Update();
    quote.Kind=PaidLicenseKind.Paramedic;quote.MinPrice=1500;quote.MaxPrice=10000;
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Lvl,9).Update();Check(Sell(out _)==PaidLicenseStatus.Rejected&&Unchanged(),"persisted PM level 10 required");
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Lvl,10).Update();quote.Kind=PaidLicenseKind.Gun;quote.MinPrice=2500;quote.MaxPrice=5000;
    var unrelated=baseline.ToList();unrelated[4]=true;db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Licenses,JsonSerializer.Serialize(unrelated)).Update();
    var pending=baseline.ToList();pending[7]=true;
    db.Execute($"CREATE TRIGGER {trigger} BEFORE INSERT ON paid_license_sales FOR EACH ROW BEGIN IF NEW.operation='{receipt}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced license receipt failure'; END IF; END");
    bool failed=false;try{Sell(out _,live:pending);}catch(Exception){failed=true;}
    Check(failed&&Unchanged()&&LicenseSnapshotRules.Decode(db.Characters.Single(c=>c.Uuid==buyer).Licenses).SequenceEqual(unrelated),"ledger failure rolls back cash city and license");
    db.Execute($"DROP TRIGGER {trigger}");
    var races=await Task.WhenAll(Enumerable.Range(0,2).Select(index=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return PaidLicenseStore.Commit(conn,quote,op,10000,100,1000,1100,baseline,pending,out _);})));
    Check(races.Count(r=>r==PaidLicenseStatus.Applied)==1,"concurrent paid license commits once");
    var row=db.GetTable<PaidLicenseReceipt>().Single(r=>r.Operation==receipt);
    var final=LicenseSnapshotRules.Decode(db.Characters.Single(c=>c.Uuid==buyer).Licenses);
    Check(row.Price==2501&&row.SellerFee==125&&row.CityCredit==2376&&db.Characters.Single(c=>c.Uuid==buyer).Money==7499&&
        db.Characters.Single(c=>c.Uuid==seller).Money==225&&db.Fractions.Single(f=>f.Id==6).Money==3476&&final[4]&&final[6]&&final[7],"one atomic conserved settlement preserves full unrelated license changes");
    // Durable token survives later legitimate revocation.
    final[6]=false;db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Licenses,JsonSerializer.Serialize(final)).Update();
    Check(PaidLicenseStore.Commit(db,quote,op,7499,225,3476,3476,final,final,out _)==PaidLicenseStatus.Rejected&&
        db.Characters.Single(c=>c.Uuid==buyer).Money==7499,"old receipt cannot repurchase after revocation");
    // Current explicit configured role grants both virtual categories; a
    // separate valid PM quote must preserve existing levels and all other bits.
    quote.Kind=PaidLicenseKind.Paramedic;quote.Price=1501;quote.MinPrice=1500;quote.MaxPrice=10000;
    var pmOp=Guid.NewGuid();
    // Existing RedAge databases may still store only the original eight bits.
    var legacy=final.Take(8).ToList();
    db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Licenses,JsonSerializer.Serialize(legacy)).Update();
    Check(JsonSerializer.Deserialize<List<bool>>(db.Characters.Single(c=>c.Uuid==buyer).Licenses).Count==8,"legacy eight-category paid license fixture persisted");
    Check(PaidLicenseStore.Commit(db,quote,pmOp,7499,225,3476,3486,legacy,legacy,out var pmResult)==PaidLicenseStatus.Applied&&
        pmResult.Receipt.SellerFee==75&&pmResult.Receipt.CityCredit==1426&&pmResult.Licenses[8]&&pmResult.Licenses[4]&&pmResult.Licenses[7]&&!pmResult.Licenses[6]&&
        db.Characters.Single(c=>c.Uuid==buyer).Money==5998&&db.Characters.Single(c=>c.Uuid==seller).Money==300&&
        db.Fractions.Single(f=>f.Id==6).Money==4912,"valid PM sale reconciles eight old categories and commits ninth with conserved split");
    db.GetTable<PaidLicenseReceipt>().Where(r=>r.Operation==pmOp.ToString("N")).Delete();
    Console.WriteLine($"{checks} paid license checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {trigger}");db.GetTable<PaidLicenseReceipt>().Where(r=>r.Operation==receipt).Delete();
    db.Fracranks.Where(r=>r.Uuid==seller||r.Uuid==buyer).Delete();
    db.Fractionranks.Where(r=>r.Fraction==9).Delete();foreach(var r in savedRanks)db.Insert(r);
    if(city==null)db.Fractions.Where(f=>f.Id==6).Delete();else db.Fractions.Where(f=>f.Id==6).Set(f=>f.Money,city.Money).Update();
    if(sellerFaction==null)db.Fractions.Where(f=>f.Id==9).Delete();else db.Fractions.Where(f=>f.Id==9).Set(f=>f.Departments,sellerFaction.Departments).Update();
    db.Accounts.Where(a=>a.Login==sellerLogin||a.Login==buyerLogin).Delete();db.Characters.Where(c=>c.Uuid==seller||c.Uuid==buyer).Delete();
}
