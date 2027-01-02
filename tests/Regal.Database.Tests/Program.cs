using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Accounts;

// Must use disposable, loopback-only database; never write game or production schemas.
if (Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME") != "regal_test" ||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST") != "127.0.0.1")
    throw new InvalidOperationException("Integration tests require a disposable regal_test database on localhost.");
var integrationConnection = new ConnectionInfo("MainDB", "127.0.0.1",
    Environment.GetEnvironmentVariable("REGAL_DB_USER") ?? throw new Exception("Missing user"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD") ?? throw new Exception("Missing password"), "regal_test");
// Allow multiple isolated, loopback-only integration servers without changing production settings.
var integrationPort = Environment.GetEnvironmentVariable("REGAL_DB_PORT");
if (integrationPort != null)
{
    if (!uint.TryParse(integrationPort,out var port) || port == 0 || port > 65535)
        throw new InvalidOperationException("Invalid disposable integration database port.");
    integrationConnection.ConnectionString = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(integrationConnection.ConnectionString){Port=port}.ConnectionString;
}
DataConnection.DefaultSettings = new DatabaseSettings(new[] { integrationConnection });
var tag = "test_" + Guid.NewGuid().ToString("N")[..16];
int count = 0;
void Check(bool condition, string name) {
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name); count++;
}
ulong? PromoUsed() { using var db = new ServerBD("MainDB"); return db.PromocodesNew.Single(x=>x.Promo==tag).Used; }
var now = DateTime.Now;
var hash = PasswordHash.Hash("Strong!TestPassword123");
Accounts NewAccount(string login, string email) => new() {
    Login=login, Email=email, Password=hash, Hwid=tag, Ip="127.0.0.1", Socialclub=tag,
    Vipdate=now, Promocodes="[]", Bonuscodes="[]", Character1=-1, Character2=-1, Character3=-2,
    Characters="[-2,-2,-2,-2,-2,-2]", @case="[0,0,0]", SubscribeEndTime=now, SubscribeTime=now,
    CollectionGifts="[]", ReceivedAward="[]", Unique=tag[..16], ExitDate=now, Ga=""
};
using(var financeSchema=new ServerBD("MainDB")) Check(FinanceLedgerStore.ConfigureCapture(financeSchema),"finance capture schema ready at startup");
FinanceLedgerTests.Run(NewAccount, Check, tag, now);
PaydayFinanceTests.Run(Check,tag);
if(args.Contains("--finance-only")) { Console.WriteLine($"{count} finance ledger database checks passed."); return; }
await BattlePassClaimTests.Run(NewAccount, Check, tag, now);
if(args.Contains("--battle-pass-only")) { Console.WriteLine($"{count} Battle Pass database checks passed."); return; }
int itemId=0;
string trigger = tag + "_note_fail";
try {
    using(var db = new ServerBD("MainDB")) {
        // A fresh schema must not reserve garage slots for old, unseeded vehicles.
        // Otherwise new auto-increment IDs can accidentally inherit those references.
        var seededVehicles=db.Vehicles.Select(v=>v.AutoId).ToList().ToHashSet();
        var seededSlots=db.Garages.ToList().Select(g=>AdminClearVehicleStore.ParseSlots(g.CarSlots)).ToArray();
        Check(seededSlots.All(slots=>slots!=null)&&seededSlots.SelectMany(slots=>slots.Values).All(seededVehicles.Contains),
            "fresh schema contains no orphan vehicle garage slots");
        Check(seededSlots.SelectMany(slots=>slots.Values).Distinct().Count()==seededSlots.Sum(slots=>slots.Count),
            "fresh schema contains no repeated vehicle garage references");
        db.Insert(new PromocodesNews { Promo=tag, Used=0 });
    }
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_wire",first=tag+"wire",destFirst=tag+"recv",sourceHolder=first+"_Owner",destHolder=destFirst+"_Owner",fault=tag+"_wire_fail";
        int source=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=sourceHolder,Balance=100});
        int dest=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=destHolder,Balance=10});
        int other=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=10});
        int sender=0,recipient=0,duplicate=0;
        int NewWireActor(string name,int bank){db.Execute("INSERT INTO characters (firstname,lastname,money,bank,lvl,adminlvl,SelectedQuest,biz) VALUES (@name,'Owner',100,@bank,3,0,'','[]')",new DataParameter("name",name),new DataParameter("bank",bank));return db.Execute<int>("SELECT LAST_INSERT_ID()");}
        try
        {
            sender=NewWireActor(first,source);recipient=NewWireActor(destFirst,dest);
            var acc=NewAccount(login,login+"@example.invalid");acc.Character1=sender;db.Insert(acc);
            var wireNowUtc=DateTime.UtcNow;
            AtmTransferQuote Quote(int amount=30,int? target=null,string holder=null,int type=1,bool admin=false,string account=null,string from=null,int? actor=null)=>AtmTransferQuote.Create(actor??sender,account??login,source,from??sourceHolder,target??dest,holder??destHolder,type,amount,admin,wireNowUtc);
            AtmTransferResult Settle(AtmTransferQuote q,int s,int d,bool dirtyS=false,bool dirtyD=false)=>AtmTransferStore.Settle(db,q,s,d,dirtyS,dirtyD,wireNowUtc);
            bool Exact(int s,int d)=>db.Money.Single(m=>m.Id==source).Balance==s&&db.Money.Single(m=>m.Id==dest).Balance==d;
            var wirePending=new AtmTransferPending();
            var q1=Quote();var q2=Quote(20);
            wirePending.Issue(q1);wirePending.Issue(q2);
            Check(wirePending.Take(q1.Token,true,wireNowUtc)==null&&wirePending.Take(q2.Token,true,wireNowUtc)==q2&&wirePending.Take(q2.Token,true,wireNowUtc)==null,"ATM stale or repeated confirmation cannot consume a newer quote");
            wirePending.Issue(q1);Check(wirePending.Take(q1.Token,false,wireNowUtc)==null&&wirePending.Take(q1.Token,true,wireNowUtc)==null,"ATM cancel consumes only matching quote");
            wirePending.Issue(q1);Check(wirePending.Take(q1.Token,true,wireNowUtc.AddSeconds(31))==null,"ATM expired confirmation rejects payment");
            wirePending.Issue(q1);wirePending.Clear();Check(wirePending.Take(q1.Token,true,wireNowUtc)==null,"ATM menu close clears quote");
            Check(Quote(0)==null&&Quote(-1)==null&&Quote(30,source)==null&&Quote(30,other,"",3)==null,"ATM invalid amount, self transfer and nonadmin reserve quote denied");
            Check(Settle(q1,100,10)?.SourceAfter==70&&Exact(70,40),"bank transfer commits both exact balances and conserves total");
            Check(Settle(q1,100,10)==null&&Exact(70,40),"stale bank transfer snapshot cannot debit again");
            Check(Settle(Quote(30,int.MaxValue),70,40)==null&&Exact(70,40),"missing recipient rejects bank transfer");
            Check(Settle(Quote(30,from:sourceHolder+"X"),70,40)==null&&Settle(Quote(30,holder:destHolder+"X"),70,40)==null&&Exact(70,40),"bank transfer rejects renamed source or recipient");
            Check(Settle(Quote(30,account:login+"X"),70,40)==null&&Settle(Quote(30,actor:recipient),70,40)==null&&Exact(70,40),"bank transfer rejects foreign initiating account or character");
            Check(Settle(Quote(71),70,40)==null&&Settle(Quote(30),70,int.MaxValue)==null&&Exact(70,40),"bank transfer rejects insufficient funds and overflow");
            duplicate=NewWireActor(destFirst+"Duplicate",dest);
            Check(Settle(Quote(),70,40)==null&&Exact(70,40),"bank transfer rejects duplicate personal bank owner");
            db.Characters.Where(c=>c.Uuid==duplicate).Delete();duplicate=0;
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={dest} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced destination failure'; END IF; END");
            try{bool wireFailed=false;try{Settle(Quote(),70,40);}catch(Exception){wireFailed=true;}Check(wireFailed&&Exact(70,40),"failed second bank update rolls back first");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var raceQuote=Quote(20);
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return AtmTransferStore.Settle(conn,raceQuote,70,40,false,false,wireNowUtc);})));
            Check(race.Count(r=>r!=null)==1&&Exact(50,60),"concurrent exact snapshot transfer settles once");
            Check(Settle(Quote(10),55,65,true,true)?.DestinationAfter==75&&Exact(45,75),"dirty authorized prior bank movements merged into transfer");
            Check(Settle(Quote(5,other,"",3,true),45,10)==null&&Exact(45,75),"DB rechecks admin permission for nonpersonal recipient");
            db.Characters.Where(c=>c.Uuid==sender).Set(c=>c.Adminlvl,10).Update();
            Check(Settle(Quote(5,other,"",3,true),45,10)?.DestinationAfter==15&&db.Money.Single(m=>m.Id==source).Balance==40,"authorized admin transfer to existing nonpersonal account preserved");
            int fromSim=880000001,toSim=880000002;
            Check(!db.Characters.Any(c=>c.Sim==fromSim||c.Sim==toSim),"phone transfer test SIMs unassigned");
            db.Characters.Where(c=>c.Uuid==sender).Set(c=>c.Sim,fromSim).Update();
            db.Characters.Where(c=>c.Uuid==recipient).Set(c=>c.Sim,toSim).Update();
            AtmTransferQuote PhoneQuote(int from,int to,int targetActor)=>AtmTransferQuote.CreatePhone(sender,login,source,sourceHolder,dest,destHolder,10,from,to,targetActor,wireNowUtc);
            Check(PhoneQuote(fromSim,4386,recipient)==null&&PhoneQuote(fromSim,fromSim,recipient)==null&&PhoneQuote(fromSim,toSim,sender)==null,"phone quote rejects reserved number, own SIM, own actor");
            var phoneQuote=PhoneQuote(fromSim,toSim,recipient);
            Check(phoneQuote!=null&&phoneQuote.IsPhone&&phoneQuote.DestinationActor==recipient&&!phoneQuote.Admin&&phoneQuote.DestinationType==1,"phone quote binds exact private recipient and both SIMs");
            Check(Settle(PhoneQuote(fromSim,toSim,recipient+500000),40,75)==null&&Exact(40,75),"phone transfer denies recipient UUID substitution");
            db.Characters.Where(c=>c.Uuid==recipient).Set(c=>c.Sim,-1).Update();
            Check(Settle(phoneQuote,40,75)==null&&Exact(40,75),"phone transfer denies removed recipient SIM");
            db.Characters.Where(c=>c.Uuid==recipient).Set(c=>c.Sim,toSim).Update();
            db.Characters.Where(c=>c.Uuid==sender).Set(c=>c.Sim,-1).Update();
            Check(Settle(phoneQuote,40,75)==null&&Exact(40,75),"phone transfer denies changed sender SIM");
            db.Characters.Where(c=>c.Uuid==sender).Set(c=>c.Sim,fromSim).Update();
            duplicate=NewWireActor(destFirst+"Duplicate",other);
            db.Characters.Where(c=>c.Uuid==duplicate).Set(c=>c.Sim,toSim).Update();
            Check(Settle(phoneQuote,40,75)==null&&Exact(40,75),"phone transfer denies duplicate installed recipient number");
            db.Characters.Where(c=>c.Uuid==duplicate).Delete();duplicate=0;
            Check(Settle(phoneQuote,40,75)?.DestinationAfter==85&&Exact(30,85),"phone transfer settles existing exact two-bank transaction without hidden fee");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Accounts.Where(a=>a.Login==login).Delete();
            db.Characters.Where(c=>c.Uuid==sender||c.Uuid==recipient||c.Uuid==duplicate).Delete();
            db.Money.Where(m=>m.Id==source||m.Id==dest||m.Id==other).Delete();
        }
    }
    using(var db = new ServerBD("MainDB")) Check(await TransactionPersistence.Register(db,NewAccount(tag,tag+"@example.invalid"), tag),"registration with promo commits");
    Check(PromoUsed()==1,"promo count committed");
    using(var db = new ServerBD("MainDB")) {
        var row=db.Accounts.Single(x=>x.Login==tag);
        Check(PasswordHash.Verify("Strong!TestPassword123",row.Password,out _),"persisted password verifies");
        Check(!PasswordHash.Verify("bad",row.Password,out _),"wrong password rejected");
    }
    bool failed=false;
    try {
        using var db=new ServerBD("MainDB");
        await TransactionPersistence.Register(db,NewAccount(tag,tag+"2@example.invalid"),tag);
    } catch (Exception) { failed=true; }
    Check(failed,"duplicate login rejected by DB");
    Check(PromoUsed()==1,"duplicate registration rolls promo count back");
    using(var db = new ServerBD("MainDB")) Check(!await TransactionPersistence.Register(db,NewAccount(tag+"x",tag+"x@example.invalid"),tag+"missing"),"missing promo rejects registration");
    using(var db = new ServerBD("MainDB")) Check(!db.Accounts.Any(x=>x.Login==tag+"x"),"failed promo creates no account");
    var pending = new LatestWrites<string,int>();
    pending.Put(tag,25);
    var old = pending.Snapshot().Single();
    pending.Put(tag,40);
    using(var db = new ServerBD("MainDB")) Check(await TransactionPersistence.SetDonate(db,old.Key,old.Value),"old balance DB write succeeds");
    Check(!pending.Acknowledge(old) && pending.Count==1,"newer balance survives prior DB write");
    var current = pending.Snapshot().Single();
    using(var db = new ServerBD("MainDB")) {
        Check(await TransactionPersistence.SetDonate(db,current.Key,current.Value),"latest balance persistence succeeds");
        Check(pending.Acknowledge(current) && pending.Count==0,"latest DB commit acknowledges only matching write");
        Check(db.Accounts.Single(x=>x.Login==tag).Redbucks==40,"latest persisted balance correct");
        Check(await TransactionPersistence.SetDonate(db,tag,40),"unchanged row still acknowledged");
        Check(!await TransactionPersistence.SetDonate(db,tag+"bad",1),"missing account balance write rejected");
        Check(!await TransactionPersistence.SetDonate(db,tag,-1),"negative balance rejected");
        itemId=db.InsertWithInt32Identity(new ItemsData{DataId=tag,ItemId=1,ItemCount=1,Location="test",SlotId=0});
        db.Insert(new Notes{ItemId=itemId,Name=tag,Text="test"});
        // Intentional failure on 2nd statement, confined to disposable test schema.
        db.Execute($"CREATE TRIGGER {trigger} BEFORE DELETE ON notes FOR EACH ROW BEGIN IF OLD.Item_Id = {itemId} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test rollback'; END IF; END");
    }
    bool deleteFailed=false;
    try { using var db=new ServerBD("MainDB"); await TransactionPersistence.DeleteItem(db,itemId); }
    catch(Exception) { deleteFailed=true; }
    Check(deleteFailed,"item delete fails when note delete fails");
    using(var db=new ServerBD("MainDB")) {
        Check(db.ItemsData.Any(x=>x.AutoId==itemId)&&db.Notes.Any(x=>x.ItemId==itemId),"rollback restores item and note");
        db.Execute($"DROP TRIGGER {trigger}");
        await TransactionPersistence.DeleteItem(db,itemId);
        Check(!db.ItemsData.Any(x=>x.AutoId==itemId)&&!db.Notes.Any(x=>x.ItemId==itemId),"item and note removed together");
        await TransactionPersistence.DeleteItem(db,itemId);
        Check(!db.ItemsData.Any(x=>x.AutoId==itemId),"deletion retry is idempotent");
    }
    // Same prepared command used by the real client error logger.
    var builder=new MySqlConnector.MySqlConnectionStringBuilder{Server="127.0.0.1",Port=integrationPort==null?3306u:uint.Parse(integrationPort),
      Database="regal_test",UserID=Environment.GetEnvironmentVariable("REGAL_DB_USER"),
      Password=Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),SslMode=MySqlConnector.MySqlSslMode.None};
    await using(var cn=new MySqlConnector.MySqlConnection(builder.ConnectionString))
    {
        await cn.OpenAsync();
        using(var setup=new MySqlConnector.MySqlCommand("CREATE TABLE IF NOT EXISTS client_tc (time datetime, path varchar(50), callback varchar(100), message varchar(1000))",cn))
            await setup.ExecuteNonQueryAsync();
        var punctuation="Quoted apostrophe ' and semicolon ; and backslash \\ with Unicode Ю";
        using(var cmd=LogStatement.ClientError(now,tag,"sample",punctuation).CreateCommand())
        {
            cmd.Connection=cn;
            Check(!cmd.CommandText.Contains(punctuation) && cmd.Parameters.Count==4,"log content kept out of SQL text");
            Check(await cmd.ExecuteNonQueryAsync()==1,"parameterized log inserted");
        }
        using(var read=new MySqlConnector.MySqlCommand("SELECT message FROM client_tc WHERE path=@tag",cn))
        {
            read.Parameters.AddWithValue("@tag",tag);
            Check((string)await read.ExecuteScalarAsync()==punctuation,"log punctuation and Unicode round trip");
        }
        using(var cmd=LogStatement.ClientError(now,tag,"sample",new string('x',1100)).CreateCommand())
        { cmd.Connection=cn; Check(await cmd.ExecuteNonQueryAsync()==1,"oversized client log safely bounded"); }
        using(var cleanup=new MySqlConnector.MySqlCommand("DELETE FROM client_tc WHERE path=@tag",cn))
        {cleanup.Parameters.AddWithValue("@tag",tag);await cleanup.ExecuteNonQueryAsync();}
    }
    string MakeSessionHash()
    {
        if (!RememberToken.TryDigest(RememberToken.Generate(),"social","device",out var hashValue)) throw new Exception("token digest failed");
        return hashValue;
    }
    var nowUtc = DateTime.UtcNow;
    var oldSession = MakeSessionHash(); var newSession = MakeSessionHash(); var extraSession = MakeSessionHash();
    using(var db=new ServerBD("MainDB"))
    {
        db.Insert(new Sessions{Login=tag,Hash=new string('a',64),Data=nowUtc.AddDays(30)});
        Check(await RememberSessionStore.Issue(db,tag,oldSession,hash,nowUtc),"session issued after password authentication");
        Check(db.Sessions.Count(x=>x.Login==tag)==1 && db.Sessions.Single(x=>x.Login==tag).Hash==oldSession,"legacy session removed; only digest saved");
        Check(!await RememberSessionStore.Issue(db,tag,new string('a',64),hash,nowUtc),"legacy digest cannot be issued");
        Check(!await RememberSessionStore.Rotate(db,"wrong-account",oldSession,newSession,hash,nowUtc),"other account cannot consume token");
    }
    async Task<bool> TryRotate(string hashValue) { using var db=new ServerBD("MainDB");return await RememberSessionStore.Rotate(db,tag,oldSession,hashValue,hash,nowUtc); }
    var concurrent=await Task.WhenAll(TryRotate(newSession),TryRotate(extraSession));
    Check(concurrent.Count(x=>x)==1,"concurrent replay consumed token exactly once");
    using(var db=new ServerBD("MainDB"))
    {
        var currentSession=db.Sessions.Single(x=>x.Login==tag);
        Check(currentSession.Hash!=oldSession && currentSession.OneTime,"rotated token replaces previous digest");
        Check(!await RememberSessionStore.Rotate(db,tag,oldSession,MakeSessionHash(),hash,nowUtc),"old token replay rejected");
        Check(!await RememberSessionStore.Rotate(db,tag,currentSession.Hash,MakeSessionHash(),hash,nowUtc.AddDays(31)),"expired token rejected");
        Check(!await RememberSessionStore.Rotate(db,tag,currentSession.Hash,MakeSessionHash(),"stale-password-hash",nowUtc),"stale password cannot rotate token");
        Check(!await RememberSessionStore.Issue(db,tag,MakeSessionHash(),"stale-password-hash",nowUtc),"stale password cannot mint token");
        await RememberSessionStore.Revoke(db,tag);
        Check(!db.Sessions.Any(x=>x.Login==tag),"logout/revocation deletes remembered session");
        Check(!await RememberSessionStore.Rotate(db,tag,currentSession.Hash,MakeSessionHash(),hash,nowUtc),"revoked token rejected");
    }
    using(var db=new ServerBD("MainDB"))
    {
        var existing=db.Accounts.Single(x=>x.Login==tag);
        Check(!existing.EmailVerified,"legacy email defaults to unverified");
        var resetHash=PasswordHash.Hash("new-password-value");
        Check(!await EmailProofStore.Reset(db,tag,existing.Email,hash,resetHash),"unverified email cannot reset password");
        Check(!await EmailProofStore.Confirm(db,tag,existing.Email,"wrong-hash","verified@example.invalid"),"stale authorization cannot verify");
        Check(await EmailProofStore.Confirm(db,tag,existing.Email,hash,"verified@example.invalid"),"verified address stored atomically");
        Check(db.Accounts.Single(x=>x.Login==tag).EmailVerified,"verified flag persisted");
        var duplicate = NewAccount(tag+"x","verified@EXAMPLE.INVALID");duplicate.EmailVerified=true;
        bool duplicateRejected=false;
        try{await db.InsertAsync(duplicate);}catch(Exception){duplicateRejected=true;}
        Check(duplicateRejected && !db.Accounts.Any(x=>x.Login==tag+"x"),"DB unique index prevents duplicate verified address even with different case");

        Check(!await EmailProofStore.Reset(db,tag,existing.Email,hash,resetHash),"old email proof rejected after address change");
        Check(await RememberSessionStore.Issue(db,tag,MakeSessionHash(),hash,nowUtc),"remember token exists before reset");
        Check(await EmailProofStore.Reset(db,tag,"verified@example.invalid",hash,resetHash),"verified email permits password reset");
        Check(db.Accounts.Single(x=>x.Login==tag).Password==resetHash && !db.Sessions.Any(x=>x.Login==tag),"reset commits password and revokes sessions");
        Check(!await EmailProofStore.Reset(db,tag,"verified@example.invalid",hash,PasswordHash.Hash("different-password")),"stale reset proof rejected");
    }
    int walletId=0;
    try
    {
        using(var db=new ServerBD("MainDB"))
        {
            db.Execute("INSERT INTO characters (money, SelectedQuest) VALUES (100, '')");
            walletId=db.Execute<int>("SELECT LAST_INSERT_ID()");
            Check(await TransactionPersistence.ChangeWallet(db,walletId,50),"offline wallet credit succeeds");
            Check(!await TransactionPersistence.ChangeWallet(db,walletId,-151),"offline wallet rejects insufficient money");
            Check(!await TransactionPersistence.ChangeWallet(db,walletId,int.MaxValue),"offline wallet rejects overflow");
            Check(!await TransactionPersistence.ChangeWallet(db,0,10),"invalid character rejects credit");
            Check(db.Characters.Single(x=>x.Uuid==walletId).Money==150,"rejected wallet mutations leave balance unchanged");
        }
        async Task<bool> WalletCredit(){using var db=new ServerBD("MainDB");return await TransactionPersistence.ChangeWallet(db,walletId,1);}
        var credits=await Task.WhenAll(Enumerable.Range(0,30).Select(_=>WalletCredit()));
        Check(credits.All(x=>x),"concurrent credits commit");
        using(var db=new ServerBD("MainDB"))
        {
            Check(db.Characters.Single(x=>x.Uuid==walletId).Money==180,"concurrent credits do not lose updates");
            Check(await TransactionPersistence.ChangeWallet(db,walletId,-180),"exact withdrawal brings wallet to zero");
            db.Characters.Where(x=>x.Uuid==walletId).Set(x=>x.IsDelete,true).Update();
            Check(!await TransactionPersistence.ChangeWallet(db,walletId,10),"deleted character cannot receive balance adjustment");
            Check(!await TransactionPersistence.ChangeDonate(db,tag,-999),"RB insufficient debit rejected");
            var before=db.Accounts.Single(x=>x.Login==tag).Redbucks;
            Check(await TransactionPersistence.ChangeDonate(db,tag.ToUpperInvariant(),100),"canonical account RB adjustment committed");
            Check(!await TransactionPersistence.ChangeDonate(db,tag,int.MaxValue),"RB overflow rejected");
            Check(!await TransactionPersistence.ChangeDonate(db,"nonexistent-"+tag,100),"missing account fails");
            Check(db.Accounts.Single(x=>x.Login==tag).Redbucks==before+100,"rejected RB changes leave stored balance intact");
            db.Characters.Where(x=>x.Uuid==walletId).Set(x=>x.IsDelete,false).Update();
            Check(TransactionPersistence.Exchange(db,tag,walletId,before+90,100),"exchange persists both balances together");
            Check(!TransactionPersistence.Exchange(db,tag,int.MaxValue,before+80,200),"exchange missing wallet rejects");
            Check(db.Accounts.Single(x=>x.Login==tag).Redbucks==before+90 && db.Characters.Single(x=>x.Uuid==walletId).Money==100,"failed exchange rolls back both balances");
            var duplicateCase=NewAccount(tag.ToUpperInvariant(),"duplicate-case@example.invalid");
            await db.InsertAsync(duplicateCase);
            try
            {
                Check(!await TransactionPersistence.SetDonate(db,tag,999),"ambiguous canonical account cannot receive snapshot");
                Check(!await TransactionPersistence.ChangeDonate(db,tag,1),"ambiguous canonical account cannot receive delta");
                Check(db.Accounts.Single(x=>x.Login==tag).Redbucks==before+90 && db.Accounts.Single(x=>x.Login==tag.ToUpperInvariant()).Redbucks==0,"ambiguous account changes roll back both rows");
            }
            finally {db.Accounts.Where(x=>x.Login==tag.ToUpperInvariant()).Delete();}


        }
    }
    finally {if(walletId>0){using var db=new ServerBD("MainDB");db.Characters.Where(x=>x.Uuid==walletId).Delete();}}
    using(var db=new ServerBD("MainDB"))
    {
        db.Accounts.Where(a=>a.Login==tag).Set(a=>a.Redbucks,10000).Update();
        var result=SapperStore.Execute(db,tag,10000,"start",null,0,0,100);
        Check(result.Applied && result.Balance==9900 && result.State.Progress==0 && result.State.Revealed.Length==0,"start atomically debits and hides mine positions");
        string round=result.State.Id;
        var repeatStart=SapperStore.Execute(db,tag,9900,"start",null,0,0,100);
        Check(!repeatStart.Applied && repeatStart.State.Id==round && repeatStart.Balance==9900,"active round blocks second debit");
        var persisted=db.GetTable<SapperRoundRow>().Single(r=>r.Login==tag);
        int safe=(persisted.Mines[0]-'0'+1)%5;
        Check(!SapperStore.Execute(db,tag,9900,"pick",round,1,safe,0).Applied,"skipped row cannot be selected");
        Check(!SapperStore.Execute(db,tag,9900,"pick",Guid.NewGuid().ToString("N"),0,safe,0).Applied,"wrong round cannot be selected");
        result=SapperStore.Execute(db,tag,9900,"pick",round,0,safe,0);
        Check(result.Applied && result.State.Progress==1 && result.State.Revealed.Length==1 && result.Balance==9900,"safe choice persisted, unrevealed rows hidden");
        Check(!SapperStore.Execute(db,tag,9900,"pick",round,0,safe,0).Applied,"replayed cell rejected");
        result=SapperStore.Execute(db,tag,9900,"cashout",round,0,0,0);
        Check(result.Applied && result.State.Settled && result.Balance==10010 && result.State.Payout==110,"verified cashout and RB credit commit atomically");
        Check(!SapperStore.Execute(db,tag,10010,"cashout",round,0,0,0).Applied,"cashout replay cannot credit again");
        Check(!SapperStore.Execute(db,tag,10010,"start",null,0,0,100).Applied,"stale start cannot debit another round");
        result=SapperStore.Execute(db,tag,10010,"start",round,0,0,100);
        Check(result.Applied && result.State.Id!=round,"new round has a different scope");
        persisted=db.GetTable<SapperRoundRow>().Single(r=>r.Login==tag);
        result=SapperStore.Execute(db,tag,9910,"pick",result.State.Id,0,persisted.Mines[0]-'0',0);
        Check(result.Applied && result.State.Settled && result.State.Payout==0 && result.Balance==9910,"mine loses wager without credit");
        Check(!SapperStore.Execute(db,tag,9910,"cashout",result.State.Id,0,0,0).Applied,"loss cannot be cashed out");
        result=SapperStore.Execute(db,tag,9910,"start",result.State.Id,0,0,100);
        round=result.State.Id;
        var resumed=SapperStore.Execute(db,tag,9810,"view",null,0,0,0);
        Check(resumed.State.Id==round && !resumed.State.Settled,"round can resume from durable DB state");
        db.Accounts.Where(a=>a.Login==tag).Set(a=>a.Redbucks,int.MaxValue).Update();
        result=SapperStore.Execute(db,tag,int.MaxValue,"cashout",round,0,0,0);
        Check(!result.Applied && !result.State.Settled,"cap preserves pending cashout without losing stake");
        db.Accounts.Where(a=>a.Login==tag).Set(a=>a.Redbucks,500).Update();
        result=SapperStore.Execute(db,tag,500,"cashout",round,0,0,0);
        Check(result.Applied && result.Balance==600,"pending cashout can settle after capacity restored");
        result=SapperStore.Execute(db,tag,600,"start",result.State.Id,0,0,100);
        round=result.State.Id;
        persisted=db.GetTable<SapperRoundRow>().Single(r=>r.Login==tag);
        for(int row=0;row<7;row++)
        {
            int pick=(persisted.Mines[row]-'0'+1)%5;
            result=SapperStore.Execute(db,tag,500,"pick",round,row,pick,0);
            Check(result.Applied && result.State.Progress==row+1,"ordered safe row "+row+" persisted");
        }
        Check(result.State.Settled && result.Balance==800 && result.State.Payout==300,"seventh safe row pays exactly once");
        result=SapperStore.Execute(db,tag,800,"start",result.State.Id,0,0,100);
        round=result.State.Id;
        string failTrigger=tag+"_sapper_fail";
        db.Execute($"CREATE TRIGGER {failTrigger} BEFORE UPDATE ON sapper_rounds FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
        try
        {
            bool failedSettlement=false;
            try{SapperStore.Execute(db,tag,700,"cashout",round,0,0,0);}catch(Exception){failedSettlement=true;}
            Check(failedSettlement && db.Accounts.Single(a=>a.Login==tag).Redbucks==700 &&
                !db.GetTable<SapperRoundRow>().Single(r=>r.Login==tag).Settled,"failed state write rolls back payout");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {failTrigger}");}
        var concurrentRound=round;
        bool Cashout(){try{using var connection=new ServerBD("MainDB");return SapperStore.Execute(connection,tag,700,"cashout",concurrentRound,0,0,0).Applied;}catch(InvalidOperationException){return false;}}
        var settlements=await Task.WhenAll(Task.Run(Cashout),Task.Run(Cashout));
        Check(settlements.Count(x=>x)==1 && db.Accounts.Single(a=>a.Login==tag).Redbucks==800,"concurrent cashout credits one time");

        db.GetTable<SapperRoundRow>().Where(r=>r.Login==tag).Delete();
    }
    int compChar=0, unrelated=0;
    var rewardIds=new List<int>();
    try
    {
        using var db=new ServerBD("MainDB");
        db.Execute("INSERT INTO characters (money, SelectedQuest) VALUES (100, '')");
        compChar=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (money, SelectedQuest) VALUES (10, '')");
        unrelated=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Accounts.Where(a=>a.Login==tag).Set(a=>a.Character1,compChar).Set(a=>a.Redbucks,100).Update();
        var wareName="warehouse_"+compChar;
        db.Insert(new ItemsData{DataId=wareName,Location="warehouse",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});
        int AddComp(string login,int uuid,int cash,int rb,int item){
            int id=db.InsertWithInt32Identity(new Compensations{Login=login,UUID=uuid,Money=cash,Donate=rb,ItemID=item,Data="data",Title="test",Text="",Toggled=true});
            rewardIds.Add(id);return id;
        }
        int other=AddComp("different-login",compChar,500,500,1);
        int wrongUuid=AddComp(tag,unrelated,500,500,1);
        int reward=AddComp(tag,compChar,30,20,1);
        Check(CompensationStore.Claim(db,tag,unrelated,10,100,new int[0],x=>x==1).Status==CompensationStatus.NotOwned,"unowned character cannot claim");
        var claim=CompensationStore.Claim(db,tag,compChar,100,100,new[]{1},x=>x==1);
        Check(claim.Status==CompensationStatus.Claimed && claim.Reward.AutoId==reward && claim.Cash==130 && claim.Rb==120,"compensation claims correct target only");
        Check(claim.Item!=null && claim.Item.SlotId==2 && db.ItemsData.Count(x=>x.DataId==wareName)==2,"warehouse grant avoids DB and reserved cache slots");
        Check(!db.Compensation.Single(c=>c.AutoId==reward).Toggled && db.Compensation.Single(c=>c.AutoId==other).Toggled && db.Compensation.Single(c=>c.AutoId==wrongUuid).Toggled,"recipient guard and one-time receipt");
        Check(CompensationStore.Claim(db,tag,compChar,130,120,new int[0],x=>x==1).Status==CompensationStatus.None,"replay claims nothing");
        int cap=AddComp("0",compChar,int.MaxValue,0,1);
        Check(CompensationStore.Claim(db,tag,compChar,130,120,new int[0],x=>x==1).Status==CompensationStatus.Capacity,"overflow preserves entire reward");
        Check(db.Compensation.Single(c=>c.AutoId==cap).Toggled && db.ItemsData.Count(x=>x.DataId==wareName)==2,"overflow creates no item");
        db.Compensation.Where(c=>c.AutoId==cap).Delete();
        int invalid=AddComp(tag,0,10,10,50000);
        Check(CompensationStore.Claim(db,tag,compChar,130,120,new int[0],x=>x==1).Status==CompensationStatus.Invalid,"invalid item prevents partial compensation");
        db.Compensation.Where(c=>c.AutoId==invalid).Delete();
        int rollback=AddComp(tag,0,10,10,1);
        string failTrigger=tag+"_comp_fail";
        db.Execute($"CREATE TRIGGER {failTrigger} BEFORE UPDATE ON compensation FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
        try
        {
            bool claimFailed=false;
            try{CompensationStore.Claim(db,tag,compChar,130,120,new int[0],x=>x==1);}catch(Exception){claimFailed=true;}
            Check(claimFailed && db.Accounts.Single(a=>a.Login==tag).Redbucks==120 && db.Characters.Single(c=>c.Uuid==compChar).Money==130 &&
                db.ItemsData.Count(x=>x.DataId==wareName)==2 && db.Compensation.Single(c=>c.AutoId==rollback).Toggled,"failure rolls back item, cash, RB and claim");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {failTrigger}");}
        bool ClaimOnce(){try{using var connection=new ServerBD("MainDB");return CompensationStore.Claim(connection,tag,compChar,130,120,new int[0],x=>x==1).Status==CompensationStatus.Claimed;}catch(InvalidOperationException){return false;}}
        var claims=await Task.WhenAll(Task.Run(ClaimOnce),Task.Run(ClaimOnce));
        Check(claims.Count(x=>x)==1 && db.Characters.Single(c=>c.Uuid==compChar).Money==140 && db.Accounts.Single(a=>a.Login==tag).Redbucks==130 &&
            db.ItemsData.Count(x=>x.DataId==wareName)==3,"concurrent compensation gives each component once");
        Check(WarehouseStore.Insert(db,compChar,0,1,"",new int[0])==null,"warehouse rejects Debug item");
        Check(WarehouseStore.Insert(db,compChar,1,1,"",Enumerable.Range(0,short.MaxValue+1))==null,"warehouse full never wraps slot index");
        var clothing=WarehouseStore.Insert(db,compChar,-1,1,"123_0_True",new int[0]);
        Check(clothing!=null && clothing.ItemId==-1 && clothing.AutoId>0 &&
            db.ItemsData.Count(x=>x.DataId==wareName)==4,"ordinary warehouse insert preserves signed clothing ID");

    }
    finally
    {
        using var db=new ServerBD("MainDB");
        foreach(int id in rewardIds)db.Compensation.Where(c=>c.AutoId==id).Delete();
        if(compChar>0){string name="warehouse_"+compChar;db.ItemsData.Where(c=>c.DataId==name).Delete();}
        db.Characters.Where(c=>c.Uuid==compChar||c.Uuid==unrelated).Delete();
    }
    int payoutChar=0;
    string prefix=tag+":";
    try
    {
        using var db=new ServerBD("MainDB");
        db.Execute("INSERT INTO characters (money, bank, SelectedQuest) VALUES (1000, 0, '')");
        payoutChar=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var first=PayoutStore.Enqueue(db,prefix+"one",payoutChar,100,false);
        Check(first!=null&&first.Uuid==payoutChar&&!first.Settled,"durable payout intent created");
        Check(PayoutStore.Enqueue(db,prefix+"one",payoutChar,100,false)!=null,"same obligation idempotent");
        Check(PayoutStore.Enqueue(db,prefix+"one",payoutChar,101,false)==null,"conflicting amount rejected");
        var paid=PayoutStore.SettleWallet(db,prefix+"one",payoutChar,1000);
        Check(paid.Applied&&paid.Balance==1100,"wallet payout and receipt commit together");
        Check(!PayoutStore.SettleWallet(db,prefix+"one",payoutChar,1100).Applied,"replay cannot pay twice");
        PayoutStore.Enqueue(db,prefix+"cap",payoutChar,int.MaxValue,false);
        Check(!PayoutStore.SettleWallet(db,prefix+"cap",payoutChar,1100).Applied&&!db.GetTable<PayoutRow>().Single(r=>r.Source==prefix+"cap").Settled,"capacity retains payout");
        PayoutStore.Enqueue(db,prefix+"rollback",payoutChar,20,false);
        string failTrigger=tag+"_payout_fail";
        db.Execute($"CREATE TRIGGER {failTrigger} BEFORE UPDATE ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
        try
        {
            bool payoutFailed=false;
            try{PayoutStore.SettleWallet(db,prefix+"rollback",payoutChar,1100);}catch(Exception){payoutFailed=true;}
            Check(payoutFailed&&db.Characters.Single(c=>c.Uuid==payoutChar).Money==1100&&!db.GetTable<PayoutRow>().Single(r=>r.Source==prefix+"rollback").Settled,"failed receipt rolls back wallet credit");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {failTrigger}");}
        bool Pay(){try{using var conn=new ServerBD("MainDB");return PayoutStore.SettleWallet(conn,prefix+"rollback",payoutChar,1100).Applied;}catch(InvalidOperationException){return false;}}
        var payment=await Task.WhenAll(Task.Run(Pay),Task.Run(Pay));
        Check(payment.Count(x=>x)==1&&db.Characters.Single(c=>c.Uuid==payoutChar).Money==1120,"concurrent payout pays once");
        uint draw=db.Lottery.Select(x=>x.Number).Single();
        string ticketFail=tag+"_ticket_fail";
        db.Execute($"CREATE TRIGGER {ticketFail} BEFORE INSERT ON lottery_players FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
        try
        {
            bool ticketFailed=false;
            try{LotteryStore.Buy(db,draw,payoutChar,1120);}catch(Exception){ticketFailed=true;}
            Check(ticketFailed&&db.Characters.Single(c=>c.Uuid==payoutChar).Money==1120&&!db.LotteryPlayers.Any(t=>t.Number==draw),"ticket insert failure rolls back debit");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {ticketFail}");}
        var ticket=LotteryStore.Buy(db,draw,payoutChar,1120);
        Check(ticket!=null&&ticket.Ticket==1&&ticket.Balance==620,"lottery ticket and wallet debit commit together");
        Check(LotteryStore.Buy(db,draw,payoutChar,1120)==null,"stale wallet state rejects ticket");
        Check(LotteryStore.Buy(db,draw,payoutChar,620)!=null,"second ticket purchased");
        Check(LotteryStore.Buy(db,draw,payoutChar,120)==null,"insufficient wallet rejects ticket");
        string drawFail=tag+"_draw_fail";
        db.Execute($"CREATE TRIGGER {drawFail} BEFORE UPDATE ON lottery FOR EACH ROW BEGIN IF NEW.number<>OLD.number THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
        try
        {
            bool drawFailed=false;
            try{LotteryStore.Draw(db,draw);}catch(Exception){drawFailed=true;}
            Check(drawFailed&&db.Lottery.Single().Number==draw&&!db.GetTable<PayoutRow>().Any(r=>r.Source=="lottery:"+draw),"draw advancement failure rolls back payout intent");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {drawFail}");}
        var won=LotteryStore.Draw(db,draw);
        Check(won!=null&&won.Payout.Uuid==payoutChar&&won.Payout.Amount==700&&db.Lottery.Single().Number==draw+1,"draw and durable obligation committed together");
        var replayDraw=LotteryStore.Draw(db,draw);
        Check(replayDraw!=null&&replayDraw.Payout.Source==won.Payout.Source&&replayDraw.Payout.Detail==won.Payout.Detail,"draw retry returns same winner");
        Check(db.GetTable<PayoutRow>().Count(r=>r.Source==won.Payout.Source)==1,"one payout per draw");
        int bankId=db.InsertWithInt32Identity(new Moneys{Type=1,Holder="Payout_Test",Balance=50});
        try
        {
            db.Characters.Where(c=>c.Uuid==payoutChar).Set(c=>c.Firstname,"Payout").Set(c=>c.Lastname,"Test").Set(c=>c.Bank,bankId).Update();
            PayoutStore.Enqueue(db,prefix+"bank",payoutChar,25,true);
            Check(!PayoutStore.SettleBank(db,prefix+"bank",payoutChar,bankId+1,50).Applied,"payout cannot target a foreign bank");
            var bankResult=PayoutStore.SettleBank(db,prefix+"bank",payoutChar,bankId,50);
            Check(bankResult.Applied&&bankResult.Balance==75&&db.GetTable<PayoutRow>().Single(r=>r.Source==prefix+"bank").PaidBank==bankId,"bank credit and durable destination receipt");
            Check(!PayoutStore.SettleBank(db,prefix+"bank",payoutChar,bankId,75).Applied,"bank payout replay rejected");
        }
        finally{db.Money.Where(m=>m.Id==bankId).Delete();}

        db.GetTable<PayoutRow>().Where(r=>r.Source==won.Payout.Source).Delete();
        db.LotteryPlayers.Where(r=>r.Number==draw).Delete();
        db.Lottery.Set(r=>r.Number,draw).Update();
    }
    finally
    {
        using var db=new ServerBD("MainDB");
        db.GetTable<PayoutRow>().Where(r=>r.Source.StartsWith(prefix)).Delete();
        if(payoutChar>0)db.Characters.Where(c=>c.Uuid==payoutChar).Delete();
    }
    int seller=0,buyer=0,buyer2=0,bank1=0,bank2=0,vehicle=0,lot=0,houseBank=0,bizBank=0,bizId=0;
    string lotPrefix="";string houseId="";string extraHouseId="";
    var auctionIds=new List<int>();
    try
    {
        using var db=new ServerBD("MainDB");
        int NewChar(string first,string last){
            db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES (@first,@last,100,'','[]')",new LinqToDB.Data.DataParameter("first",first),new LinqToDB.Data.DataParameter("last",last));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        seller=NewChar("Auction","Seller");buyer=NewChar("Auction","Buyer");buyer2=NewChar("Auction","BuyerTwo");
        bank1=db.InsertWithInt32Identity(new Moneys{Type=1,Holder="Auction_Buyer",Balance=5000});
        bank2=db.InsertWithInt32Identity(new Moneys{Type=1,Holder="Auction_BuyerTwo",Balance=5000});
        db.Characters.Where(c=>c.Uuid==buyer).Set(c=>c.Bank,bank1).Update();
        db.Characters.Where(c=>c.Uuid==buyer2).Set(c=>c.Bank,bank2).Update();
        vehicle=db.InsertWithInt32Identity(new Vehicles{Number="AUCT123",Holder="Auction_Seller",Model="test",Health=100,Fuel=50,Components="{}",Tag=""});
        Check(AuctionStore.Create(db,2,vehicle,buyer,"wrong","","",100,nowUtc.AddHours(1))==null,"nonowner cannot list vehicle");
        Check(AuctionStore.Create(db,3,vehicle,seller,"unsupported","","",100,nowUtc.AddHours(1))==null,"unsupported item auction cannot remove an item");
        string listingFail=tag+"_listing_fail";
        db.Execute($"CREATE TRIGGER {listingFail} BEFORE INSERT ON auctions FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
        try
        {
            bool listingFailed=false;
            try{AuctionStore.Create(db,2,vehicle,seller,"failed","","",100,nowUtc.AddHours(1));}catch(Exception){listingFailed=true;}
            Check(listingFailed&&db.Vehicles.Single(v=>v.AutoId==vehicle).Holder=="Auction_Seller","failed listing restores ownership");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {listingFail}");}

        var listed=AuctionStore.Create(db,2,vehicle,seller,"vehicle","","",100,nowUtc.AddHours(1));
        lot=listed.AutoId;auctionIds.Add(lot);lotPrefix="auction-refund:"+lot+":";
        Check(lot>0&&db.Vehicles.Single(v=>v.AutoId==vehicle).Holder=="Auction_Seller_Auction","listing and vehicle escrow commit together");
        db.Vehicles.Where(v=>v.AutoId==vehicle).Set(v=>v.Holder,"Unexpected_Owner").Update();
        Check(AuctionStore.PlaceBid(db,lot,0,100,buyer,bank1,5000,200,nowUtc)==null,"missing escrow rejects bid without debit");
        db.Vehicles.Where(v=>v.AutoId==vehicle).Set(v=>v.Holder,"Auction_Seller_Auction").Update();

        Check(AuctionStore.Create(db,2,vehicle,seller,"duplicate","","",100,nowUtc.AddHours(1))==null,"duplicate active listing rejected");
        Check(AuctionStore.PlaceBid(db,lot,0,100,buyer,bank2,5000,200,nowUtc)==null,"foreign bank cannot bid");
        Check(AuctionStore.PlaceBid(db,lot,0,100,buyer,bank1,5000,6000,nowUtc)==null,"insufficient funds cannot bid");
        var bid=AuctionStore.PlaceBid(db,lot,0,100,buyer,bank1,5000,200,nowUtc);
        Check(bid!=null&&bid.Balance==4798&&bid.Auction.LastBetUUID==buyer&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(lotPrefix))==0,"first bid commits fee and creates no imaginary refund");
        Check(AuctionStore.PlaceBid(db,lot,0,100,buyer2,bank2,5000,300,nowUtc)==null,"stale prior bid rejected");
        string failTrigger=tag+"_auction_fail";
        db.Execute($"CREATE TRIGGER {failTrigger} BEFORE UPDATE ON auctions FOR EACH ROW BEGIN IF NEW.lastPrice<>OLD.lastPrice THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
        try
        {
            bool bidFailed=false;
            try{AuctionStore.PlaceBid(db,lot,buyer,200,buyer2,bank2,5000,300,nowUtc);}catch(Exception){bidFailed=true;}
            Check(bidFailed&&db.Money.Single(m=>m.Id==bank2).Balance==5000&&!db.GetTable<PayoutRow>().Any(r=>r.Source.StartsWith(lotPrefix)),"failed new bid rolls back debit and refund");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {failTrigger}");}
        AuctionBidResult ConcurrentBid()
        {using var connection=new ServerBD("MainDB");return AuctionStore.PlaceBid(connection,lot,buyer,200,buyer2,bank2,5000,300,nowUtc);}
        var competing=await Task.WhenAll(Task.Run(ConcurrentBid),Task.Run(ConcurrentBid));
        Check(competing.Count(x=>x!=null)==1,"concurrent identical new bids debit once");
        var second=competing.Single(x=>x!=null);
        Check(second!=null&&second.Balance==4697&&db.GetTable<PayoutRow>().Single(r=>r.Source==lotPrefix+"200").Uuid==buyer,"outbid escrow records exact refund");
        Check(AuctionStore.PlaceBid(db,lot,buyer2,300,seller,bank1,4798,400,nowUtc)==null,"seller cannot bid on own lot");
        Check(AuctionStore.Settle(db,lot,buyer2,300,nowUtc,false,0,0,null,null)==null,"unexpired auction not settled without admin force");
        string settleFail=tag+"_settle_fail";
        db.Execute($"CREATE TRIGGER {settleFail} BEFORE UPDATE ON auctions FOR EACH ROW BEGIN IF NEW.isEnd<>OLD.isEnd THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
        try
        {
            bool saleFailed=false;
            try{AuctionStore.Settle(db,lot,buyer2,300,nowUtc,true,0,0,null,null);}catch(Exception){saleFailed=true;}
            Check(saleFailed&&!db.Auctions.Single(a=>a.AutoId==lot).IsEnd&&db.Vehicles.Single(v=>v.AutoId==vehicle).Holder=="Auction_Seller_Auction"&&
                !db.GetTable<PayoutRow>().Any(r=>r.Source=="auction-sale:"+lot),"failed final receipt rolls back transfer and seller payout");
        }
        finally{db.Execute($"DROP TRIGGER IF EXISTS {settleFail}");}
        var sale=AuctionStore.Settle(db,lot,buyer2,300,nowUtc,true,0,0,null,null);
        Check(sale!=null&&sale.Sold&&db.Vehicles.Single(v=>v.AutoId==vehicle).Holder=="Auction_BuyerTwo"&&db.Auctions.Single(a=>a.AutoId==lot).IsEnd,"vehicle ownership and completion commit");
        Check(db.GetTable<PayoutRow>().Single(r=>r.Source=="auction-sale:"+lot).Amount==300,"seller obligation only for completed transfer");
        Check(AuctionStore.Settle(db,lot,buyer2,300,nowUtc,true,0,0,null,null)==null,"settlement replay rejected");
        houseBank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=10});
        houseId="990"+(seller%100000).ToString();
        int hid=int.Parse(houseId);
        db.Insert(new Houses{Id=houseId,Owner="Auction_Seller",Type=0,Position="{}",Price=1000,Locked=0,Garage=0,Bank=houseBank,Roommates="{}",Alarm=0});
        var houseLot=AuctionStore.Create(db,0,hid,seller,"house","","",100,nowUtc.AddHours(1));
        auctionIds.Add(houseLot.AutoId);
        Check(db.Houses.Single(h=>h.Id==houseId).Owner=="","house escrow persisted");
        var returned=AuctionStore.Settle(db,houseLot.AutoId,0,100,nowUtc,true,houseBank,72,null,null);
        Check(returned!=null&&!returned.Sold&&db.Houses.Single(h=>h.Id==houseId).Owner=="Auction_Seller"&&!db.GetTable<PayoutRow>().Any(r=>r.Source=="auction-sale:"+houseLot.AutoId),"no-bid house returns without seller payout");
        var cancelLot=AuctionStore.Create(db,0,hid,seller,"house again","","",100,nowUtc.AddHours(1));
        auctionIds.Add(cancelLot.AutoId);
        Check(AuctionStore.PlaceBid(db,cancelLot.AutoId,0,100,buyer2,bank2,4697,200,nowUtc)!=null,"house bid before eligibility change");
        extraHouseId=(hid+1).ToString();
        db.Insert(new Houses{Id=extraHouseId,Owner="Auction_BuyerTwo",Type=0,Position="{}",Price=1000,Locked=0,Garage=0,Bank=houseBank,Roommates="{}",Alarm=0});
        var cancelled=AuctionStore.Settle(db,cancelLot.AutoId,buyer2,200,nowUtc,true,houseBank,72,null,null);
        Check(cancelled!=null&&!cancelled.Sold&&db.Houses.Single(h=>h.Id==houseId).Owner=="Auction_Seller"&&
            db.GetTable<PayoutRow>().Single(r=>r.Source=="auction-cancel:"+cancelLot.AutoId).Uuid==buyer2&&
            !db.GetTable<PayoutRow>().Any(r=>r.Source=="auction-sale:"+cancelLot.AutoId),"ineligible winner gets refund and seller receives original house");

        bizBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=10});
        bizId=990000+seller;
        db.Insert(new Businesses{Id=bizId,Owner="Auction_Seller",Sellprice=1000,Type=0,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=bizBank,Mafia=-1,Orders="[]",Tax=0.1});
        var bizLot=AuctionStore.Create(db,1,bizId,seller,"business","","",100,nowUtc.AddHours(1));
        auctionIds.Add(bizLot.AutoId);
        Check(db.Businesses.Single(b=>b.Id==bizId).Owner=="Государство","business owner escrow persisted");
        var bizBid=AuctionStore.PlaceBid(db,bizLot.AutoId,0,100,buyer,bank1,4798,200,nowUtc);
        Check(bizBid!=null,"business bid accepted");
        var bizSale=AuctionStore.Settle(db,bizLot.AutoId,buyer,200,nowUtc,true,bizBank,72,"[]","[]");
        Check(bizSale!=null&&bizSale.Sold&&db.Businesses.Single(b=>b.Id==bizId).Owner=="Auction_Buyer"&&db.Characters.Single(c=>c.Uuid==buyer).Biz.Contains(bizId.ToString()),"business transfer and authoritative character list commit");
    }
    finally
    {
        using var db=new ServerBD("MainDB");
        foreach(int id in auctionIds){db.GetTable<PayoutRow>().Where(r=>r.Source.StartsWith("auction-refund:"+id+":")||r.Source=="auction-sale:"+id||r.Source=="auction-cancel:"+id).Delete();db.Auctions.Where(a=>a.AutoId==id).Delete();}
        if(vehicle>0)db.Vehicles.Where(v=>v.AutoId==vehicle).Delete();
        if(houseId!="")db.Houses.Where(h=>h.Id==houseId).Delete();
        if(extraHouseId!="")db.Houses.Where(h=>h.Id==extraHouseId).Delete();
        if(bizId>0)db.Businesses.Where(b=>b.Id==bizId).Delete();
        db.Money.Where(m=>m.Id==bank1||m.Id==bank2||m.Id==houseBank||m.Id==bizBank).Delete();
        db.Characters.Where(c=>c.Uuid==seller||c.Uuid==buyer||c.Uuid==buyer2).Delete();
    }
    {
        using var db=new ServerBD("MainDB");
        string sourceLogin=tag+"_Ref",ownerLogin=tag+"_Owner";
        int NewReferralChar(string name)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Referral',100,3,'','[]')",new LinqToDB.Data.DataParameter("name",name));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int invited=NewReferralChar("Invited"),owner=NewReferralChar("Owner");
        var sourceAccount=NewAccount(sourceLogin,sourceLogin+"@example.invalid");
        sourceAccount.Character1=invited;sourceAccount.Redbucks=10;
        var ownerAccount=NewAccount(ownerLogin,ownerLogin+"@example.invalid");
        ownerAccount.Character1=owner;ownerAccount.Redbucks=20;
        db.Insert(sourceAccount);db.Insert(ownerAccount);

        ReferralRewardRow Tier(int n)=>new ReferralRewardRow{Cash=200+n,Rb=5,VipRank=4,VipDays=1,FreeCase=true};
        ReferralClaim Recipient(ServerBD conn)=>ReferralStore.ClaimRecipient(conn,sourceLogin,invited,owner,ownerLogin,100,10,Array.Empty<int>(),Tier,now);
        try
        {
            Check(!ReferralStore.Register(db,sourceLogin,invited,sourceLogin,invited,"Invited","test",now),"self-referral registration rejected");
            Check(ReferralStore.Register(db,sourceLogin,invited,ownerLogin,owner,"Invited","test",now),"referral link and account persisted atomically");
            Check(!ReferralStore.Register(db,sourceLogin,invited,ownerLogin,owner,"Invited","test",now),"duplicate referral registration rejected");
            Check(ReferralStore.ClaimRecipient(db,ownerLogin,invited,owner,ownerLogin,100,10,Array.Empty<int>(),Tier,now)==null,"self referral and foreign account rejected");
            Check(ReferralStore.ClaimRecipient(db,sourceLogin,invited,owner,ownerLogin,101,10,Array.Empty<int>(),Tier,now)==null,"stale referral balance rejected");
            db.Characters.Where(c=>c.Uuid==invited).Set(c=>c.Lvl,2).Update();
            Check(Recipient(db)==null,"underlevel referral not claimed");
            db.Characters.Where(c=>c.Uuid==invited).Set(c=>c.Lvl,3).Update();
            var fail=tag+"_ref_fail";
            db.Execute($"CREATE TRIGGER {fail} BEFORE UPDATE ON refferals FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
            try
            {
                bool bad=false;try{Recipient(db);}catch(Exception){bad=true;}
                Check(bad&&db.Characters.Single(c=>c.Uuid==invited).Money==100&&db.Accounts.Single(a=>a.Login==sourceLogin).Refpresent==0&&
                    !db.ItemsData.Any(i=>i.DataId==WarehouseStore.LocationName(invited))&&!db.GetTable<ReferralRewardRow>().Any(r=>r.Source==sourceLogin),"referral failure rolls back cash, cases, flag and owner obligation");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            var referralAttempts=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return Recipient(conn);
            })));
            Check(referralAttempts.Count(x=>x!=null)==1,"concurrent recipient claims commit once");
            var result=referralAttempts.Single(x=>x!=null);
            Check(result!=null&&result.Cash==1600&&result.Rb==110&&result.Items.Count==3,"recipient gets exact money, RB, three cases");
            Check(db.Accounts.Single(a=>a.Login==sourceLogin).Refpresent==1&&db.Refferals.Single(r=>r.Uuid==invited).Success==true,"claim flag and successful referral commit together");
            var referralPending=db.GetTable<ReferralRewardRow>().Single(r=>r.Source==sourceLogin);
            Check(!referralPending.Settled&&referralPending.Owner==ownerLogin.ToLowerInvariant()&&referralPending.Cash==200&&db.Characters.Single(c=>c.Uuid==owner).Money==100,"offline owner receives durable pending obligation without stale write");
            Check(Recipient(db)==null,"recipient replay rejected");
            Check(ReferralStore.ClaimOwner(db,sourceLogin,owner,100,20,0,now,Array.Empty<int>(),now)==null,"wrong owner cannot claim");
            Check(ReferralStore.ClaimOwner(db,ownerLogin,owner,101,20,0,now,Array.Empty<int>(),now)==null,"stale owner balance retains obligation");
            Check(ReferralStore.ClaimOwner(db,ownerLogin,owner,100,20,0,now,Enumerable.Range(0,short.MaxValue+1),now)==null&&!db.GetTable<ReferralRewardRow>().Single(r=>r.Source==sourceLogin).Settled,"full warehouse leaves owner reward pending");
            var ownerFail=tag+"_owner_fail";
            db.Execute($"CREATE TRIGGER {ownerFail} BEFORE UPDATE ON referral_rewards FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
            try
            {
                bool bad=false;try{ReferralStore.ClaimOwner(db,ownerLogin,owner,100,20,0,now,Array.Empty<int>(),now);}catch(Exception){bad=true;}
                Check(bad&&db.Characters.Single(c=>c.Uuid==owner).Money==100&&db.Accounts.Single(a=>a.Login==ownerLogin).Viplvl==0&&
                    !db.ItemsData.Any(i=>i.DataId==WarehouseStore.LocationName(owner))&&!db.GetTable<ReferralRewardRow>().Single(r=>r.Source==sourceLogin).Settled,
                    "owner receipt failure rolls back cash, RB, VIP and item");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {ownerFail}");}
            var ownerAttempts=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return ReferralStore.ClaimOwner(conn,ownerLogin,owner,100,20,0,now,Array.Empty<int>(),now);
            })));
            Check(ownerAttempts.Count(x=>x!=null)==1,"concurrent owner claims commit once");
            var ownerClaim=ownerAttempts.Single(x=>x!=null);
            Check(ownerClaim!=null&&ownerClaim.Cash==300&&ownerClaim.Rb==25&&ownerClaim.VipRank==4&&ownerClaim.VipDate==now.AddDays(1)&&ownerClaim.Items.Count==1,"owner receives cash RB case and correct VIP");
            Check(db.GetTable<ReferralRewardRow>().Single(r=>r.Source==sourceLogin).Settled&&db.Accounts.Single(a=>a.Login==ownerLogin).Viplvl==4,"owner award and receipt committed");
            Check(ReferralStore.ClaimOwner(db,ownerLogin,owner,300,25,4,now.AddDays(1),Array.Empty<int>(),now)==null,"owner replay rejected");
            Check(ReferralStore.ExtendVip(4,now.AddDays(1),4,1,now).date==now.AddDays(2),"equal VIP extends existing time");
            Check(ReferralStore.ExtendVip(4,now.AddDays(-1),2,1,now)==(2,now.AddDays(1)),"expired VIP starts from current time");
        }
        finally
        {
            db.GetTable<ReferralRewardRow>().Where(r=>r.Source==sourceLogin).Delete();
            db.Refferals.Where(r=>r.Uuid==invited).Delete();
            db.ItemsData.Where(r=>r.DataId==WarehouseStore.LocationName(invited)||r.DataId==WarehouseStore.LocationName(owner)).Delete();
            db.Accounts.Where(a=>a.Login==sourceLogin||a.Login==ownerLogin).Delete();
            db.Characters.Where(c=>c.Uuid==invited||c.Uuid==owner).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string container=tag+"_i";
        ItemsData Item(int id,int slot,int qty,string meta="")=>new ItemsData{AutoId=id,DataId=container,Location="inventory",SlotId=(short)slot,ItemId=3,ItemCount=qty,ItemData=meta};
        var original=Item(0,0,10);
        original.AutoId=db.InsertWithInt32Identity(original);
        try
        {
            Check(!InventoryMoveStore.Move(db,original,null,Item(original.AutoId,0,11),Item(0,1,1),container,"inventory",1),"inventory store rejects created quantity");
            var fail=tag+"_inv_fail";
            db.Execute($"CREATE TRIGGER {fail} BEFORE INSERT ON items_data FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
            try
            {
                bool bad=false;try{InventoryMoveStore.Move(db,original,null,Item(original.AutoId,0,7),Item(0,1,3),container,"inventory",1);}catch(Exception){bad=true;}
                Check(bad&&db.ItemsData.Single(r=>r.AutoId==original.AutoId).ItemCount==10&&db.ItemsData.Count(r=>r.DataId==container)==1,"failed split rolls back source quantity");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            var newSource=Item(original.AutoId,0,7);var newTarget=Item(0,1,3);
            Check(InventoryMoveStore.Move(db,original,null,newSource,newTarget,container,"inventory",1)&&newTarget.AutoId>0&&newTarget.AutoId!=original.AutoId,"split allocates committed identity");
            Check(db.ItemsData.Where(r=>r.DataId==container).Sum(r=>r.ItemCount)==10,"split conserves total count");
            Check(!InventoryMoveStore.Move(db,original,null,Item(original.AutoId,0,7),Item(0,1,3),container,"inventory",1),"stale replay rejected");
            var mergedRow=Item(newTarget.AutoId,1,10);
            var results=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return InventoryMoveStore.Move(conn,newSource,newTarget,null,Item(newTarget.AutoId,1,10),container,"inventory",1);
            })));
            Check(results.Count(x=>x)==1,"concurrent merge commits once");
            Check(db.ItemsData.Count(r=>r.DataId==container)==1&&db.ItemsData.Single(r=>r.AutoId==newTarget.AutoId).ItemCount==10,"merge removes exhausted source without duplicate");
            var moved=Item(newTarget.AutoId,2,10);
            Check(InventoryMoveStore.Move(db,mergedRow,null,null,moved,container,"inventory",2),"full move preserves original SQL identity");
            Check(db.ItemsData.Single(r=>r.AutoId==newTarget.AutoId).SlotId==2,"full move persists slot");
            var other=Item(0,3,1,"different");other.AutoId=db.InsertWithInt32Identity(other);
            Check(!InventoryMoveStore.Move(db,moved,null,null,Item(newTarget.AutoId,3,10),container,"inventory",3),"unseen occupied target rejected");
            Check(InventoryMoveStore.Move(db,moved,other,Item(other.AutoId,2,1,"different"),Item(newTarget.AutoId,3,10),container,"inventory",3),"swap persists both distinct item identities and metadata");
            var contenders=new[]{Item(other.AutoId,2,1,"different"),Item(newTarget.AutoId,3,10)};
            var simultaneous=await Task.WhenAll(contenders.Select(row=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return InventoryMoveStore.Move(conn,row,null,null,Item(row.AutoId,4,row.ItemCount.Value,row.ItemData),container,"inventory",4);}
                catch(MySql.Data.MySqlClient.MySqlException){return false;}
                catch(MySqlConnector.MySqlException){return false;}
            })));
            Check(simultaneous.Count(x=>x)==1&&db.ItemsData.Count(r=>r.DataId==container&&r.SlotId==4)==1,"competing distinct source moves cannot fill same empty slot twice");
        }
        finally{db.ItemsData.Where(r=>r.DataId==container).Delete();}
    }
    {
        using var db=new ServerBD("MainDB");
        string container=tag+"_batch";
        ItemsData Row(int id,int slot,int qty,string meta="")=>new ItemsData{AutoId=id,DataId=container,Location="inventory",SlotId=(short)slot,ItemId=3,ItemCount=qty,ItemData=meta};
        InventorySlotChange Change(ItemsData before,ItemsData after)=>new InventorySlotChange{Before=before,After=after};
        int Char(string name){db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Batch',100,3,'','[]')",new LinqToDB.Data.DataParameter("name",name));return db.Execute<int>("SELECT LAST_INSERT_ID()");}
        int batchBuyer=Char("Buyer"),batchSeller=Char("Seller");
        try
        {
            var fail=tag+"_batch_fail";
            db.Execute($"CREATE TRIGGER {fail} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.slotId=1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
            try
            {
                bool bad=false;try{InventoryBatchStore.Apply(db,new[]{Change(null,Row(0,0,10)),Change(null,Row(0,1,2))},3,"",12);}catch(Exception){bad=true;}
                Check(bad&&!db.ItemsData.Any(x=>x.DataId==container),"failed second grant insert rolls back entire batch");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            var one=Row(0,0,10);var two=Row(0,1,2);
            Check(InventoryBatchStore.Apply(db,new[]{Change(null,one),Change(null,two)},3,"",12)&&one.AutoId>0&&two.AutoId>0&&one.AutoId!=two.AutoId,"multi-slot grant gives committed identities");
            Check(!InventoryBatchStore.Apply(db,new[]{Change(null,Row(0,0,1))},3,"",1),"occupied slot cannot be overwritten by grant");
            Check(!InventoryBatchStore.Apply(db,new[]{Change(one,Row(one.AutoId,0,11,"forged"))},3,"",1),"batch cannot change old item metadata");

            InventorySlotChange[] TransferPlan()=>new[]{Change(one,Row(one.AutoId,0,1)),Change(two,Row(two.AutoId,1,10)),Change(null,Row(0,2,1))};
            Check(!InventoryBatchStore.Apply(db,TransferPlan(),sideEffect:()=>InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,100,100,101))&&
                db.ItemsData.Single(r=>r.AutoId==one.AutoId).ItemCount==10&&db.Characters.Single(c=>c.Uuid==batchBuyer).Money==100,"insufficient batchBuyer cash rolls back inventory movement");
            Check(!InventoryBatchStore.Apply(db,TransferPlan(),sideEffect:()=>InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,100,99,30))&&
                db.Characters.Single(c=>c.Uuid==batchBuyer).Money==100&&db.ItemsData.Single(r=>r.AutoId==one.AutoId).ItemCount==10,"stale batchSeller balance rolls back batchBuyer debit and items");
            var nullMeta=Row(0,5,1,null);nullMeta.AutoId=db.InsertWithInt32Identity(nullMeta);
            Check(InventoryBatchStore.Apply(db,new[]{Change(Row(nullMeta.AutoId,5,1,""),null),Change(null,Row(nullMeta.AutoId,6,1,""))}),"legacy null metadata matches normalized cache without losing identity");
            db.ItemsData.Where(r=>r.AutoId==nullMeta.AutoId).Delete();
            var purchase=TransferPlan();
            Check(InventoryBatchStore.Apply(db,purchase,sideEffect:()=>InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,100,100,30))&&
                db.Characters.Single(c=>c.Uuid==batchBuyer).Money==70&&db.Characters.Single(c=>c.Uuid==batchSeller).Money==130&&
                db.ItemsData.Where(r=>r.DataId==container).Sum(r=>r.ItemCount)==12,"purchase commits wallet debit credit and multi-slot transfer together");
            Check(!InventoryBatchStore.Apply(db,TransferPlan(),sideEffect:()=>InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,70,130,30))&&
                db.Characters.Single(c=>c.Uuid==batchSeller).Money==130,"stale purchase cannot pay twice");
            bool Fare(int buyerCash,int sellerCash,int amount)=>TaxiFareStore.Settle(db,()=>InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,buyerCash,sellerCash,amount));
            bool CashEquals(int passengerCash,int driverCash)=>db.Characters.Single(c=>c.Uuid==batchBuyer).Money==passengerCash&&db.Characters.Single(c=>c.Uuid==batchSeller).Money==driverCash;
            Check(!Fare(70,130,90)&&CashEquals(70,130),"taxi insufficient passenger cash does not mint driver money");
            Check(!Fare(70,129,30)&&CashEquals(70,130),"taxi stale driver balance rolls back passenger debit");
            bool fareFailed=false;
            try{TaxiFareStore.Settle(db,()=>{if(!InventoryBatchStore.TransferWallets(db,batchBuyer,batchSeller,70,130,30))throw new Exception("test setup");throw new InvalidOperationException("forced taxi transaction failure");});}
            catch(InvalidOperationException){fareFailed=true;}
            Check(fareFailed&&CashEquals(70,130),"taxi exception after debit and credit rolls both back");
            var fareRace=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return TaxiFareStore.Settle(conn,()=>InventoryBatchStore.TransferWallets(conn,batchBuyer,batchSeller,70,130,30));})));
            Check(fareRace.Count(x=>x)==1&&CashEquals(40,160),"taxi concurrent exact snapshot settles once, conserves cash and pays $30/km");
            Check(!Fare(70,130,30)&&CashEquals(40,160),"taxi replay of stale balances cannot charge again");

        }
        finally
        {
            db.ItemsData.Where(r=>r.DataId==container).Delete();
            db.Characters.Where(c=>c.Uuid==batchBuyer||c.Uuid==batchSeller).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string name=tag+"atm",holder=name+"_Owner";
        int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=holder,Balance=200});int actor=0,other=0;
        int NewAtmActor(string first,int bankId){db.Execute("INSERT INTO characters (firstname,lastname,money,bank,lvl,SelectedQuest,biz) VALUES (@name,'Owner',100,@bank,3,'','[]')",new LinqToDB.Data.DataParameter("name",first),new LinqToDB.Data.DataParameter("bank",bankId));return db.Execute<int>("SELECT LAST_INSERT_ID()");}
        try
        {
            actor=NewAtmActor(name,bank);
            bool Exact(int cash,int balance)=>db.Characters.Single(c=>c.Uuid==actor).Money==cash&&db.Money.Single(x=>x.Id==bank).Balance==balance;
            Check(AtmCashStore.TryPlan(true,999,100,200,out var all)&&all.Amount==100&&all.CashAfter==0&&all.BankAfter==300,"ATM deposit clamps to available source and conserves");
            Check(AtmCashStore.TryPlan(false,999,100,200,out all)&&all.Amount==200&&all.CashAfter==300&&all.BankAfter==0,"ATM withdrawal clamps to bank and conserves");
            Check(!AtmCashStore.TryPlan(true,int.MinValue,100,200,out _)&&!AtmCashStore.TryPlan(true,0,100,200,out _)&&!AtmCashStore.TryPlan(false,1,int.MaxValue,200,out _)&&!AtmCashStore.TryPlan(true,1,100,int.MaxValue,out _),"ATM invalid amount and destination overflow rejected");
            Check(AtmCashStore.CheckOwner(db,actor,bank,holder),"ATM verifies actual personal bank ownership");
            var deposit=AtmCashStore.Settle(db,actor,bank,holder,true,30,100,200,false);
            Check(deposit?.Amount==30&&Exact(70,230),"ATM deposit commits both balances together");
            var withdrawal=AtmCashStore.Settle(db,actor,bank,holder,false,20,70,230,false);
            Check(withdrawal?.Amount==20&&Exact(90,210),"ATM withdrawal commits both balances together");
            Check(AtmCashStore.Settle(db,actor,bank,holder,false,30,70,230,false)==null&&Exact(90,210),"ATM stale wallet/bank snapshot rejected");
            Check(AtmCashStore.Settle(db,actor,bank,holder,false,30,90,200,false)==null&&Exact(90,210),"ATM stale bank snapshot rolls back wallet");
            Check(AtmCashStore.Settle(db,actor,bank,holder+"X",false,30,90,210,false)==null&&Exact(90,210),"ATM wrong holder rejected");
            other=NewAtmActor(name+"x",bank);
            Check(!AtmCashStore.CheckOwner(db,actor,bank,holder)&&AtmCashStore.Settle(db,actor,bank,holder,false,30,90,210,false)==null&&Exact(90,210),"ATM ambiguous shared account denied");
            db.Characters.Where(c=>c.Uuid==other).Delete();other=0;
            string fault=tag+"_atm_fail";
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={bank} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ATM failure'; END IF; END");
            try{bool atmFailed=false;try{AtmCashStore.Settle(db,actor,bank,holder,true,30,90,210,false);}catch(Exception){atmFailed=true;}Check(atmFailed&&Exact(90,210),"ATM late bank write failure rolls wallet back");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return AtmCashStore.Settle(conn,actor,bank,holder,true,30,90,210,false);})));
            Check(race.Count(x=>x!=null)==1&&Exact(60,240),"ATM concurrent identical snapshot settles only once");
            Check(AtmCashStore.Settle(db,actor,bank,holder,false,10,60,250,false)==null&&Exact(60,240),"ATM unmarked mismatch cannot overwrite persisted amount");
            Check(AtmCashStore.Settle(db,actor,bank,holder,false,30,60,250,true)?.Amount==30&&Exact(90,220),"ATM explicitly dirty prior bank credit and withdrawal committed atomically");
        }
        finally
        {
            if(actor>0)db.Characters.Where(c=>c.Uuid==actor).Delete();if(other>0)db.Characters.Where(c=>c.Uuid==other).Delete();db.Money.Where(m=>m.Id==bank).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string first=tag+"tax",owner=first+"_Owner";
        int bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=200});
        int actor=0,id=0;string fault=tag+"_tax_fail";
        try
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Owner',100,3,'','[]')",new DataParameter("name",first));
            actor=db.Execute<int>("SELECT LAST_INSERT_ID()");id=980000+actor;
            db.Insert(new Houses{Id=id.ToString(),Owner=owner,Type=2,Position="{}",Price=10000,Garage=0,Bank=bank,Roommates="{}"});
            bool Exact(int cash,int balance)=>db.Characters.Single(c=>c.Uuid==actor).Money==cash&&db.Money.Single(m=>m.Id==bank).Balance==balance;
            AtmCashResult Settle(int amount,int cash,int reserve,bool dirty=false,string name=null,int price=10000,int house=0)=>AtmCashStore.SettleHouseTax(db,actor,house==0?id:house,bank,name??owner,"",price,0,amount,cash,reserve,dirty);
            Check(AtmCashStore.TryPlanHouseTax(10000,0,80,100,400,out var plan)&&plan.Amount==37&&plan.BankAfter==437&&plan.CashAfter==63,"house tax clamps to VIP reserve capacity");
            Check(!AtmCashStore.TryPlanHouseTax(10000,0,101,100,200,out _)&&!AtmCashStore.TryPlanHouseTax(10000,0,int.MinValue,100,200,out _),"house tax insufficient cash and invalid amount rejected");
            Check(Settle(30,100,200)?.Amount==30&&Exact(70,230),"house tax deposit persists debit and reserve together");
            Check(Settle(30,100,200)==null&&Exact(70,230),"house tax stale payment cannot debit a second time");
            Check(Settle(30,70,230,name:owner+"X")==null&&Exact(70,230),"house tax rejects wrong owner");
            Check(Settle(30,70,230,price:20000)==null&&Exact(70,230),"house tax rejects stale market price");
            Check(Settle(70,70,200)==null&&Exact(70,230),"house tax rejects stale reserve balance");
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={bank} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced reserve failure'; END IF; END");
            try{bool reserveFailed=false;try{Settle(40,70,230);}catch(Exception){reserveFailed=true;}Check(reserveFailed&&Exact(70,230),"house tax reserve failure rolls back cash");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return AtmCashStore.SettleHouseTax(conn,actor,id,bank,owner,"",10000,0,30,70,230,false);})));
            Check(race.Count(x=>x!=null)==1&&Exact(40,260),"house tax concurrent same snapshot settles once");
            Check(Settle(10,40,255,true)?.BankAfter==265&&Exact(30,265),"house tax merges dirty reserve movement before charging");
            db.Houses.Where(h=>h.Id==id.ToString()).Set(h=>h.Owner,"Different_Owner").Update();
            Check(Settle(10,30,265)==null&&Exact(30,265),"house tax cannot credit former owner's property");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            if(id>0)db.Houses.Where(h=>h.Id==id.ToString()).Delete();
            if(actor>0)db.Characters.Where(c=>c.Uuid==actor).Delete();
            db.Money.Where(m=>m.Id==bank).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string first=tag+"biztax",owner=first+"_Owner",login=tag+"_biztax",fault=tag+"_biztax_fail";
        int bank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=200});
        int actor=0,id=0,bizTaxLot=0;
        try
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Owner',100,3,'','[]')",new DataParameter("name",first));
            actor=db.Execute<int>("SELECT LAST_INSERT_ID()");id=990000+actor;
            string list="["+id+"]";
            db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Biz,list).Update();
            var account=NewAccount(login,login+"@example.invalid");account.Character1=actor;account.Viplvl=2;db.Insert(account);
            db.Insert(new Businesses{Id=id,Owner=owner,Sellprice=10000,Type=0,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=bank,Orders="[]",Tax=0.05});
            bool Exact(int cash,int balance)=>db.Characters.Single(c=>c.Uuid==actor).Money==cash&&db.Money.Single(m=>m.Id==bank).Balance==balance;
            AtmCashResult Settle(int amount,int cash,int reserve,bool dirty=false,string name=null,double tax=0.05,int price=10000,int vip=2,string user=null,int target=0)=>AtmCashStore.SettleBusinessTax(db,actor,target==0?id:target,bank,name??owner,user??login,"",0,price,tax,vip,amount,cash,reserve,dirty);
            Check(AtmCashStore.TryGetBusinessTaxLimit(10000,0.05,2,out int limit)&&limit==1680&&AtmCashStore.TryPlanBusinessTax(10000,0.05,2,100,100,1640,out var planned)&&planned.Amount==40&&planned.BankAfter==1680,"business tax preserves VIP/rate and clamps reserve capacity");
            Check(!AtmCashStore.TryGetBusinessTaxLimit(10000,double.NaN,2,out _)&&!AtmCashStore.TryGetBusinessTaxLimit(int.MaxValue,double.MaxValue,2,out _)&&!AtmCashStore.TryGetBusinessTaxLimit(10000,-1,2,out _),"business tax rejects invalid rates and overflow");
            Check(!AtmCashStore.TryPlanBusinessTax(10000,0.05,2,101,100,200,out _)&&!AtmCashStore.TryPlanBusinessTax(10000,0.05,2,int.MinValue,100,200,out _),"business tax rejects insufficient cash and negative amount");
            Check(Settle(30,100,200)?.BankId==bank&&Exact(70,230),"business tax debit and reserve credit commit together");
            Check(Settle(30,100,200)==null&&Settle(30,70,200)==null&&Exact(70,230),"business tax stale wallet or reserve rejected");
            Check(Settle(30,70,230,name:owner+"X")==null&&Settle(30,70,230,user:login+"X")==null&&Exact(70,230),"business tax rejects foreign owner or account");
            Check(Settle(30,70,230,tax:0.04)==null&&Settle(30,70,230,price:20000)==null&&Settle(30,70,230,vip:3)==null&&Exact(70,230),"business tax rejects changed price rate or VIP quote");
            db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Biz,"[]").Update();
            Check(Settle(30,70,230)==null&&Exact(70,230),"business tax requires persisted character business membership");
            db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Biz,"["+id+","+id+"]").Update();
            Check(Settle(30,70,230)==null&&Exact(70,230),"business tax rejects duplicate list membership");
            db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Biz,list).Update();
            db.Insert(new Businesses{Id=id+1,Owner=owner,Sellprice=10000,Type=0,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=bank,Orders="[]",Tax=0.05});
            Check(Settle(30,70,230)==null&&Exact(70,230),"business tax refuses shared reserve account");
            db.Businesses.Where(b=>b.Id==id+1).Delete();
            bizTaxLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=id,CreateUUID=actor,Title="tax conflict",Text="",Image="",Time=DateTime.UtcNow.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(Settle(30,70,230)==null&&Exact(70,230),"business tax refuses active auction asset");
            db.Auctions.Where(a=>a.AutoId==bizTaxLot).Delete();bizTaxLot=0;
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={bank} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced business reserve failure'; END IF; END");
            try{bool bizTaxFailed=false;try{Settle(30,70,230);}catch(Exception){bizTaxFailed=true;}Check(bizTaxFailed&&Exact(70,230),"business tax late reserve failure rolls wallet back");}finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return AtmCashStore.SettleBusinessTax(conn,actor,id,bank,owner,login,"",0,10000,0.05,2,30,70,230,false);})));
            Check(race.Count(x=>x!=null)==1&&Exact(40,260),"business tax concurrent identical snapshot settles once");
            Check(Settle(10,40,255,true)?.BankAfter==265&&Exact(30,265),"business tax merges dirty reserve before new credit");
            db.Businesses.Where(b=>b.Id==id).Set(b=>b.Owner,"Different_Owner").Update();
            Check(Settle(10,30,265)==null&&Exact(30,265),"business tax cannot fund former owned property");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            if(bizTaxLot>0)db.Auctions.Where(a=>a.AutoId==bizTaxLot).Delete();
            if(id>0)db.Businesses.Where(b=>b.Id==id||b.Id==id+1).Delete();
            db.Accounts.Where(a=>a.Login==login).Delete();
            if(actor>0)db.Characters.Where(c=>c.Uuid==actor).Delete();
            db.Money.Where(m=>m.Id==bank).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        int NewTradeChar(string name)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Trade',100,3,'','[]')",new LinqToDB.Data.DataParameter("name",name));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int firstTrade=NewTradeChar("First"),secondTrade=NewTradeChar("Second"),foreignTrade=NewTradeChar("Foreign");
        string firstName="char_"+firstTrade,secondName="char_"+secondTrade,firstWarehouse="warehouse_"+firstTrade,secondWarehouse="warehouse_"+secondTrade;
        string NewId()=>Guid.NewGuid().ToString("N");
        ItemsData Offer(string name,int slot,int count=1)
        {
            var row=new ItemsData{DataId=name,Location="trade",SlotId=(short)slot,ItemId=3,ItemCount=count,ItemData="metadata"};
            row.AutoId=db.InsertWithInt32Identity(row);return row;
        }
        InventorySlotChange[] Move(ItemsData row,string name,string loc,int slot)=>new[]{
            new InventorySlotChange{Before=row},
            new InventorySlotChange{After=new ItemsData{AutoId=row.AutoId,DataId=name,Location=loc,SlotId=(short)slot,ItemId=row.ItemId,ItemCount=row.ItemCount,ItemData=row.ItemData}}
        };
        bool IsTrade(string id,int state)=>db.GetTable<InventoryTradeRow>().Single(r=>r.Id==id).State==state;
        int Wallet(int uuid)=>db.Characters.Single(c=>c.Uuid==uuid).Money.Value;
        try
        {
            Check(TradeStore.TryCash(100,50,40,20,out int nextFirst,out int nextSecond)&&nextFirst==80&&nextSecond==70,"bilateral cash net conserved");
            Check(!TradeStore.TryCash(100,50,-1,20,out _,out _)&&!TradeStore.TryCash(10,100,11,100,out _,out _)&&!TradeStore.TryCash(int.MaxValue,10,0,1,out _,out _),"trade rejects negative unfunded and overflowing offers");
            string id=NewId();
            Check(TradeStore.Open(db,id,firstTrade,secondTrade),"trade opens durable receipt");
            Check(!TradeStore.Open(db,NewId(),firstTrade,foreignTrade),"overlapping trade cannot open");
            var hiddenOffer=Offer(firstName,8);
            Check(!TradeStore.Settle(db,id,firstTrade,secondTrade,100,100,1,0,Move(hiddenOffer,secondName,"inventory",0)),"unseen out-of-bounds offer cannot settle");
            db.ItemsData.Where(r=>r.AutoId==hiddenOffer.AutoId).Delete();
            var aOffer=Offer(firstName,0,2);var bOffer=Offer(secondName,0,3);
            InventorySlotChange[] Plan()=>Move(aOffer,secondName,"inventory",0).Concat(Move(bOffer,firstName,"inventory",0)).ToArray();
            Check(!TradeStore.Settle(db,id,firstTrade,secondTrade,100,100,10,20,Move(aOffer,"char_"+foreignTrade,"inventory",0)),"foreign recipient rejected");
            Check(!TradeStore.Settle(db,id,firstTrade,secondTrade,100,100,10,20,Move(aOffer,secondName,"inventory",0))&&IsTrade(id,0)&&
                db.ItemsData.Single(r=>r.AutoId==aOffer.AutoId).Location=="trade","incomplete offer rolls back all item changes");
            Check(!TradeStore.Settle(db,id,firstTrade,secondTrade,100,99,10,20,Plan())&&Wallet(firstTrade)==100&&Wallet(secondTrade)==100&&IsTrade(id,0),
                "stale second wallet rolls back first and escrow");
            var failTrade=tag+"_trade_fail";
            db.Execute($"CREATE TRIGGER {failTrade} BEFORE UPDATE ON inventory_trades FOR EACH ROW BEGIN IF NEW.state=1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
            try
            {
                bool bad=false;try{TradeStore.Settle(db,id,firstTrade,secondTrade,100,100,10,20,Plan());}catch(Exception){bad=true;}
                Check(bad&&Wallet(firstTrade)==100&&Wallet(secondTrade)==100&&IsTrade(id,0)&&db.ItemsData.Single(r=>r.AutoId==aOffer.AutoId).Location=="trade",
                    "receipt failure rolls back both balances and item transfer");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {failTrade}");}
            var settled=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return TradeStore.Settle(conn,id,firstTrade,secondTrade,100,100,10,20,Plan());
            })));
            Check(settled.Count(x=>x)==1&&IsTrade(id,1),"concurrent trade settles exactly once");
            Check(Wallet(firstTrade)==110&&Wallet(secondTrade)==90&&db.ItemsData.Single(r=>r.AutoId==aOffer.AutoId).DataId==secondName&&
                db.ItemsData.Single(r=>r.AutoId==bOffer.AutoId).DataId==firstName,"both offers and wallets committed");
            Check(!TradeStore.Cancel(db,id,firstTrade,secondTrade,Array.Empty<InventorySlotChange>()),"settled trade cannot cancel");
            Check(!TradeStore.Settle(db,id,firstTrade,secondTrade,110,90,10,20,Array.Empty<InventorySlotChange>()),"settled receipt cannot replay cash");
            string cancelId=NewId();
            Check(TradeStore.Open(db,cancelId,firstTrade,secondTrade),"participants can open after successful settlement");
            var cancelA=Offer(firstName,0);var cancelB=Offer(secondName,1);
            Check(!TradeStore.Cancel(db,cancelId,firstTrade,secondTrade,Move(cancelA,secondName,"inventory",2)),"cancel cannot return to a foreign owner");
            Check(!TradeStore.Cancel(db,cancelId,firstTrade,secondTrade,Move(cancelA,firstName,"inventory",0).Concat(Move(cancelB,secondWarehouse,"warehouse",0)).ToArray()),
                "occupied return slot leaves entire cancellation pending");
            Check(TradeStore.Cancel(db,cancelId,firstTrade,secondTrade,Move(cancelA,firstWarehouse,"warehouse",0).Concat(Move(cancelB,secondWarehouse,"warehouse",0)).ToArray())&&IsTrade(cancelId,2),
                "cancellation returns both identities to correct warehouse");
            Check(Wallet(firstTrade)==110&&Wallet(secondTrade)==90&&!TradeStore.Cancel(db,cancelId,firstTrade,secondTrade,Array.Empty<InventorySlotChange>()),"cancel never pays or duplicates");
            string cashId=NewId();
            Check(TradeStore.Open(db,cashId,firstTrade,secondTrade)&&TradeStore.Settle(db,cashId,firstTrade,secondTrade,110,90,20,0,Array.Empty<InventorySlotChange>())&&
                Wallet(firstTrade)==90&&Wallet(secondTrade)==110,"cash-only trade commits durable receipt");
            Check(!TradeStore.Settle(db,cashId,firstTrade,secondTrade,90,110,20,0,Array.Empty<InventorySlotChange>()),"cash-only replay rejected");
            string racing=NewId();
            Check(TradeStore.Open(db,racing,firstTrade,secondTrade),"race trade opens");
            var raceItem=Offer(firstName,0);
            var raceResult=await Task.WhenAll(Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return TradeStore.Settle(conn,racing,firstTrade,secondTrade,90,110,5,0,Move(raceItem,secondName,"inventory",2));}
                catch(MySql.Data.MySqlClient.MySqlException){return false;}
                catch(MySqlConnector.MySqlException){return false;}
            }),Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return TradeStore.Cancel(conn,racing,firstTrade,secondTrade,Move(raceItem,firstWarehouse,"warehouse",2));}
                catch(MySql.Data.MySqlClient.MySqlException){return false;}
                catch(MySqlConnector.MySqlException){return false;}
            }));
            Check(raceResult.Count(x=>x)==1,"concurrent settlement and cancel cannot both commit");
            Check((IsTrade(racing,1)&&Wallet(firstTrade)==85&&Wallet(secondTrade)==115&&db.ItemsData.Single(r=>r.AutoId==raceItem.AutoId).DataId==secondName)||
                (IsTrade(racing,2)&&Wallet(firstTrade)==90&&Wallet(secondTrade)==110&&db.ItemsData.Single(r=>r.AutoId==raceItem.AutoId).DataId==firstWarehouse),"race leaves exactly one complete outcome");
            string abandoned=NewId();
            Check(TradeStore.Open(db,abandoned,firstTrade,secondTrade),"abandoned trade receipt created");
            var abandonedItem=Offer(firstName,0);
            Check(TradeStore.RecoverAbandoned(db)==1&&IsTrade(abandoned,2)&&db.ItemsData.Single(r=>r.AutoId==abandonedItem.AutoId).DataId==firstWarehouse,
                "startup recovery returns abandoned escrow to owner");
            Check(TradeStore.RecoverAbandoned(db)==0&&db.ItemsData.Count(r=>r.AutoId==abandonedItem.AutoId)==1,"startup recovery is idempotent");
        }
        finally
        {
            db.GetTable<InventoryTradeRow>().Where(r=>r.First==firstTrade||r.Second==firstTrade||r.First==secondTrade||r.Second==secondTrade).Delete();
            db.ItemsData.Where(r=>r.DataId==firstName||r.DataId==secondName||r.DataId==firstWarehouse||r.DataId==secondWarehouse).Delete();
            db.Characters.Where(c=>c.Uuid==firstTrade||c.Uuid==secondTrade||c.Uuid==foreignTrade).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string promoName=tag+"_Promo",p1=tag+"_P1",p2=tag+"_P2",p3=tag+"_P3";
        int RewardChar(string name)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,SelectedQuest,biz) VALUES (@name,'Reward',100,3,'','[]')",new LinqToDB.Data.DataParameter("name",name));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int rewardOne=RewardChar("RewardOne"),rewardTwo=RewardChar("RewardTwo"),rewardThree=RewardChar("RewardThree"),creator=RewardChar("Creator");
        // Use second precision matching the legacy DATETIME columns.
        var start=new DateTime(now.Ticks-now.Ticks%TimeSpan.TicksPerSecond);
        foreach(var pair in new[]{(p1,rewardOne),(p2,rewardTwo),(p3,rewardThree)})
        {
            var aReward=NewAccount(pair.Item1,pair.Item1+"@example.invalid");
            aReward.Character1=pair.Item2;aReward.Redbucks=100;aReward.Promocodes="""["noref"]""";
            aReward.SubscribeTime=start;aReward.SubscribeEndTime=start;
            db.Insert(aReward);
        }
        db.Insert(new PromocodesNews{Promo=promoName,Used=0,Rewardreceived=0,Rewardlimit=1,Createdby=(uint)creator,
            MoneyR=50,VipR=2,VipdaysR=7,MsgR="Promo",ItemsR="""[{"ID":10,"Count":3,"Data":"legacy"},{"ItemId":3,"Count":2,"Data":"test"}]"""});
        (int stack,string data) Define(int id,string data)=>(id==10||id==3?2:0,data);
        RewardResult Promo(ServerBD conn,string login,int uuid)=>RewardStore.ClaimPromo(conn,login,uuid,promoName,100,100,0,start,Array.Empty<int>(),Define,start);
        string sourceP1="promo-owner:"+p1.ToLowerInvariant()+":"+promoName.ToLowerInvariant(),sourceP2="promo-owner:"+p2.ToLowerInvariant()+":"+promoName.ToLowerInvariant(),sourceP3="promo-owner:"+p3.ToLowerInvariant()+":"+promoName.ToLowerInvariant();
        try
        {
            Check(RewardStore.SelectPromo(db,p1,rewardOne,promoName.ToLowerInvariant()).Status==RewardStatus.Applied,"promo selection resolves exact mixed-case keys");
            Check(RewardStore.SelectPromo(db,p2,rewardTwo,promoName).Status==RewardStatus.Applied,"second qualifying account selects promo before cap");
            Check(RewardStore.SelectPromo(db,p1,rewardOne,promoName).Status==RewardStatus.Already&&db.PromocodesNew.Single(r=>r.Promo==promoName).Used==2,"duplicate promo entry cannot increment used");
            Check(RewardStore.SelectPromo(db,p3,rewardOne,promoName).Status!=RewardStatus.Applied,"foreign character cannot select promo");
            var triggerReward=tag+"_promo_fail";
            db.Execute($"CREATE TRIGGER {triggerReward} BEFORE UPDATE ON accounts FOR EACH ROW BEGIN IF NEW.present<>OLD.present THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
            try
            {
                bool bad=false;try{Promo(db,p1,rewardOne);}catch(Exception){bad=true;}
                Check(bad&&db.Characters.Single(r=>r.Uuid==rewardOne).Money==100&&db.Accounts.Single(r=>r.Login==p1).Present==0&&
                    !db.ItemsData.Any(r=>r.DataId==WarehouseStore.LocationName(rewardOne))&&!db.GetTable<PayoutRow>().Any(r=>r.Source==sourceP1)&&db.PromocodesNew.Single(r=>r.Promo==promoName).Rewardreceived==0,
                    "promo receipt failure rolls back cash VIP items cap and creator obligation");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {triggerReward}");}
            var outcomes=await Task.WhenAll(new[]{(p1,rewardOne),(p2,rewardTwo)}.Select(pair=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return Promo(conn,pair.Item1,pair.Item2);
            })));
            Check(outcomes.Count(r=>r.Status==RewardStatus.Applied)==1&&outcomes.Count(r=>r.Status==RewardStatus.Exhausted)==1,"concurrent promo cap permits exactly one player");
            var winner=outcomes[0].Status==RewardStatus.Applied?(p1,rewardOne):(p2,rewardTwo);
            var paid=outcomes.Single(r=>r.Status==RewardStatus.Applied);
            string winnerSource=outcomes[0].Status==RewardStatus.Applied?sourceP1:sourceP2;
            Check(paid.Cash==150&&paid.VipRank==2&&paid.VipDate==start.AddDays(7)&&paid.Items.Sum(x=>x.ItemCount)==5&&paid.Items.Count==3,"promo cash VIP and both legacy/current item formats committed");
            Check(db.PromocodesNew.Single(r=>r.Promo==promoName).Rewardreceived==1&&db.Accounts.Single(r=>r.Login==winner.Item1).Present==1&&
                db.GetTable<PayoutRow>().Single(r=>r.Source==winnerSource).Uuid==creator&&
                db.GetTable<PayoutRow>().Count(r=>r.Source==sourceP1||r.Source==sourceP2)==1,"promo cap flag and one creator payout commit together");
            Check(RewardStore.ClaimPromo(db,winner.Item1,winner.Item2,promoName,150,100,2,start.AddDays(7),Array.Empty<int>(),Define,start).Status==RewardStatus.Already,"promo receipt replay refused");
            Check(RewardStore.SelectPromo(db,p3,rewardThree,promoName).Status==RewardStatus.Exhausted,"exhausted code cannot be newly selected");
            db.PromocodesNew.Where(r=>r.Promo==promoName).Set(r=>r.Rewardlimit,3UL).Update();
            Check(RewardStore.SelectPromo(db,p3,rewardThree,promoName).Status==RewardStatus.Applied,"new cap permits selection");
            PayoutStore.Enqueue(db,sourceP3,creator,500,false);
            Check(Promo(db,p3,rewardThree).Status==RewardStatus.Ambiguous&&db.Accounts.Single(r=>r.Login==p3).Present==0,"legacy creator-only payout not replayed");
            Check(RewardStore.PromoVip(4,start.AddDays(10),2,7,start)==(4,start.AddDays(13)),"different active VIP receives established shortened extension");
            Check(RewardStore.PromoVip(4,start.AddDays(-1),2,7,start)==(2,start.AddDays(7)),"expired VIP starts from current date");
            string subFail=tag+"_sub_fail";
            db.Execute($"CREATE TRIGGER {subFail} BEFORE INSERT ON items_data FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'");
            try
            {
                bool bad=false;try{RewardStore.Subscription(db,p3,rewardThree,100,100,50,20,10,true,Array.Empty<int>(),start);}catch(Exception){bad=true;}
                Check(bad&&db.Accounts.Single(r=>r.Login==p3).Redbucks==100&&!db.Accounts.Single(r=>r.Login==p3).IsSubscribe&&db.Characters.Single(r=>r.Uuid==rewardThree).Money==100,"failed subscription case insert rolls back debit and entitlement");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {subFail}");}
            var subscription=RewardStore.Subscription(db,p3,rewardThree,100,100,50,20,10,true,Array.Empty<int>(),start);
            Check(subscription.Status==RewardStatus.Applied&&subscription.Rb==60&&subscription.Cash==120&&subscription.SubscribeEnd==start.AddDays(30)&&
                subscription.SubscribeTime==start.AddDays(1)&&subscription.Items.Single().ItemId==255,"subscription purchase and first daily reward commit together");
            Check(RewardStore.Subscription(db,p3,rewardThree,120,60,50,20,10,true,Array.Empty<int>(),start).Status==RewardStatus.Active,"active subscription cannot be charged twice");
            Check(RewardStore.Subscription(db,p3,rewardThree,120,60,0,20,10,false,Array.Empty<int>(),start).Status==RewardStatus.NotDue,"daily bonus cannot repeat immediately");
            var daily=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");return RewardStore.Subscription(conn,p3,rewardThree,120,60,0,20,10,false,Array.Empty<int>(),start.AddDays(1));
            })));
            Check(daily.Count(r=>r.Status==RewardStatus.Applied)==1&&db.Accounts.Single(r=>r.Login==p3).Redbucks==70&&db.Characters.Single(r=>r.Uuid==rewardThree).Money==140&&
                db.ItemsData.Count(r=>r.DataId==WarehouseStore.LocationName(rewardThree)&&r.ItemId==255)==2,"concurrent daily claim credits exactly one reward");
            Check(RewardStore.Subscription(db,p3,rewardThree,140,70,0,20,10,false,Array.Empty<int>(),start.AddDays(30)).Status==RewardStatus.Expired,"expired subscription cannot grant daily reward");
            var vip=RewardStore.BuyVip(db,p3,rewardThree,140,70,20,3,0,start,start);
            Check(vip.Status==RewardStatus.Applied&&vip.Rb==50&&db.Accounts.Single(r=>r.Login==p3).Viplvl==3,"VIP purchase commits debit and entitlement");
            Check(RewardStore.BuyVip(db,p3,rewardThree,140,50,20,4,3,start.AddDays(30),start).Status==RewardStatus.Active,"active VIP follows original purchase restriction");
            Check(RewardStore.BuyVip(db,p3,rewardThree,140,50,20,4,0,start,start).Status==RewardStatus.Active&&
                db.Accounts.Single(r=>r.Login==p3).Redbucks==50,"persisted active VIP blocks stale cache repurchase");
            db.Accounts.Where(r=>r.Login==p3).Set(r=>r.IsSubscribe,false).Set(r=>r.SubscribeEndTime,start).Set(r=>r.SubscribeTime,start.AddDays(1)).Update();
            var renewed=RewardStore.Subscription(db,p3,rewardThree,140,50,20,20,10,true,Array.Empty<int>(),start);
            Check(renewed.Status==RewardStatus.Applied&&renewed.Rb==30&&renewed.Cash==140&&renewed.Items.Count==0&&renewed.SubscribeTime==start.AddDays(1),
                "renewal during existing cooldown does not repeat daily reward");
            Check(RewardStore.Subscription(db,p3,rewardThree,140,30,0,20,10,false,Enumerable.Range(0,short.MaxValue+1),start.AddDays(1)).Status!=RewardStatus.Applied&&
                db.Accounts.Single(r=>r.Login==p3).SubscribeTime==start.AddDays(1)&&db.Characters.Single(r=>r.Uuid==rewardThree).Money==140,
                "full warehouse does not consume due subscription claim");
        }
        finally
        {
            db.GetTable<PayoutRow>().Where(r=>r.Source==sourceP1||r.Source==sourceP2||r.Source==sourceP3).Delete();
            db.PromocodesNew.Where(r=>r.Promo==promoName).Delete();
            db.ItemsData.Where(r=>r.DataId==WarehouseStore.LocationName(rewardOne)||r.DataId==WarehouseStore.LocationName(rewardTwo)||r.DataId==WarehouseStore.LocationName(rewardThree)).Delete();
            db.Accounts.Where(a=>a.Login==p1||a.Login==p2||a.Login==p3).Delete();
            db.Characters.Where(c=>c.Uuid==rewardOne||c.Uuid==rewardTwo||c.Uuid==rewardThree||c.Uuid==creator).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string loginOne=tag+"_Buy1",loginTwo=tag+"_Buy2";
        int PurchaseChar(string name)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,warns,SelectedQuest,biz) VALUES (@name,'Purchase',1000,3,1,'','[]')",new LinqToDB.Data.DataParameter("name",name));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int pOne=PurchaseChar("PurchaseOne"),pTwo=PurchaseChar("PurchaseTwo");
        var first=NewAccount(loginOne,loginOne+"@example.invalid");first.Character1=pOne;first.Character3=-2;first.Redbucks=1000;first.Unique="cases_3_0";
        var second=NewAccount(loginTwo,loginTwo+"@example.invalid");second.Character1=pTwo;second.Character3=-2;second.Redbucks=1000;second.Unique="cases_3_0";
        db.Insert(first);db.Insert(second);
        string plate="Z"+Guid.NewGuid().ToString("N")[..7].ToUpperInvariant();int sim=Random.Shared.Next(100000000,999999999);
        int Rb(string login)=>db.Accounts.Single(x=>x.Login==login).Redbucks;
        int Cash(int uuid)=>db.Characters.Single(x=>x.Uuid==uuid).Money.Value;
        try
        {
            Check(PurchaseStore.TryPrice("cases_3_0","cases",3,495,out int quoted,out string consumed)&&quoted==347&&consumed=="cases_3_1","discount rounds to displayed half-up price");
            Check(PurchaseStore.TryPrice("cases_3_1","cases",3,495,out quoted,out consumed)&&quoted==495&&consumed=="cases_3_1","used discount does not apply twice");
            Check(!PurchaseStore.TryPrice("cases_3_0","cases",3,-1,out _,out _),"negative base price rejected");
            Check(PurchaseStore.PlateTier("A123B")==0&&PurchaseStore.PlateTier("A123A")==1&&PurchaseStore.PlateTier("A121B")==2&&PurchaseStore.PlateTier("A111A")==4&&PurchaseStore.PlateTier("A123BC")==5,"identical server plate tiers");
            Check(!PurchaseStore.ValidPlate("0BAD")&&!PurchaseStore.ValidPlate("TOOLONG99")&&PurchaseStore.ValidPlate("A123BC"),"plate format limits");
            var triggered=tag+"_purchase_fail";
            db.Execute($"CREATE TRIGGER {triggered} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.item_id=253 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced failure'; END IF; END");
            try
            {
                bool bad=false;try{PurchaseStore.BuyItem(db,loginOne,pOne,1000,1000,"cases_3_0","cases",3,100,false,253,2,1,"",Array.Empty<int>());}catch(Exception){bad=true;}
                Check(bad&&Rb(loginOne)==1000&&db.Accounts.Single(a=>a.Login==loginOne).Unique=="cases_3_0"&&!db.ItemsData.Any(i=>i.DataId==WarehouseStore.LocationName(pOne)),
                    "failed paid item insertion rolls back debit and discount");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {triggered}");}
            var bought=PurchaseStore.BuyItem(db,loginOne,pOne,1000,1000,"cases_3_0","cases",3,100,false,253,2,1,"",Array.Empty<int>());
            Check(bought.Applied&&bought.Price==70&&bought.Rb==930&&bought.Items.Count==2&&db.Accounts.Single(a=>a.Login==loginOne).Unique=="cases_3_1",
                "paid cases and one-time discount commit together");
            Check(!PurchaseStore.BuyItem(db,loginOne,pOne,1000,930,"cases_3_0","cases",3,100,false,253,2,1,"",Array.Empty<int>()).Applied,"stale client discount cannot be replayed");
            Check(!PurchaseStore.BuyItem(db,loginOne,pOne,1000,930,"cases_3_1",null,0,100,false,3,0,1,"",Array.Empty<int>()).Applied,"zero purchase count rejected");
            Check(!PurchaseStore.BuyItem(db,loginOne,pOne,1000,930,"cases_3_1",null,0,100,false,3,1,1,"",Enumerable.Range(0,short.MaxValue+1)).Applied&&Rb(loginOne)==930,"full warehouse cannot charge buyer");
            var plateResult=await Task.WhenAll(new[]{(loginOne,pOne,930),(loginTwo,pTwo,1000)}.Select(p=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PurchaseStore.BuyItem(conn,p.Item1,p.Item2,1000,p.Item3,null,null,0,100,true,272,1,1,plate,Array.Empty<int>());}
                catch(MySql.Data.MySqlClient.MySqlException){return new PurchaseResult();}
                catch(MySqlConnector.MySqlException){return new PurchaseResult();}
            })));
            Check(plateResult.Count(x=>x.Applied)==1&&db.ItemsData.Count(i=>i.ItemId==272&&i.ItemData==plate)==1&&Cash(pOne)+Cash(pTwo)==1900,
                "concurrent same license plate purchases charge exactly one buyer");
            var simBuy=PurchaseStore.BuyItem(db,loginTwo,pTwo,Cash(pTwo),1000,null,null,0,100,false,271,1,1,sim.ToString(),Array.Empty<int>());
            Check(simBuy.Applied&&Rb(loginTwo)==900,"SIM card and RB debit commit");
            Check(!PurchaseStore.BuyItem(db,loginOne,pOne,Cash(pOne),930,null,null,0,100,false,271,1,1,sim.ToString(),Array.Empty<int>()).Applied&&Rb(loginOne)==930,"duplicate SIM cannot charge another account");
            Check(!PurchaseStore.BuySlot(db,loginOne,3,false,930,100,0,now,now).Applied&&!PurchaseStore.BuySlot(db,loginOne,0,true,930,100,0,now,now).Applied,
                "disabled merger and existing character slots reject charge");
            var slot=PurchaseStore.BuySlot(db,loginOne,2,false,930,100,0,now,now);
            Check(slot.Applied&&slot.Rb==830&&slot.VipRank==3&&db.Accounts.Single(a=>a.Login==loginOne).Character3==-1,"slot and VIP bonus commit with debit");
            Check(!PurchaseStore.BuySlot(db,loginOne,2,false,830,100,3,slot.VipDate,now).Applied,"unlocked slot cannot be purchased twice");
            var extra=PurchaseStore.BuySlot(db,loginOne,8,true,830,100,3,slot.VipDate,now);
            Check(extra.Applied&&extra.Rb==730&&System.Text.Json.JsonSerializer.Deserialize<int[]>(db.Accounts.Single(a=>a.Login==loginOne).Characters)[5]==-1&&extra.VipDate==slot.VipDate.AddDays(30),
                "merger slot and extension committed");
            var warn=PurchaseStore.RemoveWarn(db,loginOne,pOne,730,100,1);
            Check(warn.Applied&&warn.Warns==0&&Rb(loginOne)==630&&db.Characters.Single(c=>c.Uuid==pOne).Warns==0,"warn removal and debit commit together");
            Check(!PurchaseStore.RemoveWarn(db,loginOne,pOne,630,100,1).Applied&&Rb(loginOne)==630,"stale warning cannot be purchased twice");
            db.Accounts.Where(a=>a.Login==loginTwo).Set(a=>a.Unique,"packages_0_0").Update();
            Check(!PurchaseStore.Debit(db,loginTwo,900,"packages_0_0","packages",0,2000).Applied&&db.Accounts.Single(a=>a.Login==loginTwo).Unique=="packages_0_0","failed debit retains one-time discount");
        }
        finally
        {
            db.ItemsData.Where(i=>i.DataId==WarehouseStore.LocationName(pOne)||i.DataId==WarehouseStore.LocationName(pTwo)).Delete();
            db.Execute("DELETE FROM purchase_identifier_locks WHERE value=@plate OR value=@sim",new LinqToDB.Data.DataParameter("plate",plate),new LinqToDB.Data.DataParameter("sim",sim.ToString()));
            db.Accounts.Where(a=>a.Login==loginOne||a.Login==loginTwo).Delete();db.Characters.Where(c=>c.Uuid==pOne||c.Uuid==pTwo).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string name=tag+"Pack",holder=name+"_Tester",login=name+"Login";
        db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,exp,warns,licenses,earnedmoney,SelectedQuest,biz) VALUES (@name,'Tester',1000,3,2,0,'[false,false,false,false,false,false,false,false,false]',0,'','[]')",new LinqToDB.Data.DataParameter("name",name));
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uuid;account.Redbucks=10000;account.Unique="packages_0_0";db.Insert(account);
        var start=new DateTime(2026,12,28,12,0,0);
        int cash=1000,rb=10000,level=3,exp=2,rank=0;ulong earned=0;DateTime vipDate=start;
        var licenses=Enumerable.Repeat(false,9).ToList();string unique="packages_0_0";
        PackageResult Buy(int id,int maxCars=38,IEnumerable<int> reserved=null,string requestUnique=null,int cost=100,int? requestUuid=null,ServerBD conn=null)=>
            PackageStore.Buy(conn??db,login,requestUuid??uuid,holder,cash,rb,requestUnique??unique,rank,vipDate,level,exp,earned,licenses,id,cost,100,maxCars,"{}",_=>false,_=>1,reserved??Array.Empty<int>(),start);
        int Items()=>db.ItemsData.Count(i=>i.DataId==WarehouseStore.LocationName(uuid));
        int Cars()=>db.Vehicles.Count(v=>v.Holder==holder);
        int PersistedRb()=>db.Accounts.Single(a=>a.Login==login).Redbucks;
        try
        {
            Check(PackageStore.Define(-1)==null&&PackageStore.Define(11)==null&&Enumerable.Range(0,11).All(i=>PackageStore.Define(i)!=null),"exactly eleven original donation packages");
            Check(PackageStore.Progress(3,2,30)==(4,16),"package XP uses REGAL threshold and carries remainder");
            Check(PackageStore.Progress(0,0,100)==(6,16),"package XP carries all earned levels");
            Check(!Buy(0,cost:20000).Applied&&!Buy(0,requestUnique:"packages_0_1").Applied&&PersistedRb()==10000&&Items()==0,"stale discount and insufficient RB do not grant any package component");
            Check(!Buy(0,requestUuid:uuid+100000).Applied&&PersistedRb()==10000,"foreign character rejects package");
            Check(!Buy(0,reserved:Enumerable.Range(0,short.MaxValue+1)).Applied&&Items()==0&&PersistedRb()==10000,"full warehouse cancels whole package");
            var fail=tag+"_pkg_item";
            db.Execute($"CREATE TRIGGER {fail} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.item_id=253 OR NEW.item_id=19 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced package failure'; END IF; END");
            try
            {
                bool itemFailed=false;try{Buy(0);}catch(Exception){itemFailed=true;}
                Check(itemFailed&&Items()==0&&PersistedRb()==10000&&db.Accounts.Single(a=>a.Login==login).Unique==unique,"second item failure rolls back first item and discount");
                bool vehicleFailed=false;try{Buy(4);}catch(Exception){vehicleFailed=true;}
                Check(vehicleFailed&&Cars()==0&&Items()==0&&PersistedRb()==10000,"vehicle key failure rolls back vehicle and debit");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            Check(!Buy(4,maxCars:0).Applied&&Cars()==0&&PersistedRb()==10000,"garage capacity prevents package charge");
            for(int id=0;id<=10;id++)
            {
                var def=PackageStore.Define(id);int before=Items(),carBefore=Cars(),expectedPrice=id==0?70:100;
                var result=Buy(id);
                Check(result.Applied&&result.Price==expectedPrice&&result.Cash==cash+100&&result.Rb==rb-expectedPrice&&result.Rank==def.Rank&&result.Earned==earned+100&&def.Licenses.All(x=>result.Licenses[x]),$"package {id} money, VIP, XP, licenses and debit commit");
                var progress=PackageStore.Progress(level,exp,def.Exp);
                Check(result.Level==progress.level&&result.Exp==progress.exp&&db.Characters.Single(c=>c.Uuid==uuid).Exp==progress.exp&&db.Characters.Single(c=>c.Uuid==uuid).Money==result.Cash,$"package {id} persisted progression and cash");
                Check(def.Items.All(x=>result.Items.Where(y=>y.ItemId==x.id&&y.ItemData==x.data).Sum(y=>y.ItemCount??0)==x.count)&&
                    Items()==before+def.Items.Sum(x=>x.count)+(def.SimMin>0?1:0)+(def.Vehicle!=null?1:0),$"package {id} all items delivered with exact quantities");
                if(def.Vehicle!=null)Check(Cars()==carBefore+1&&result.Vehicle.Model==def.Vehicle&&db.Vehicles.Any(v=>v.AutoId==result.Vehicle.AutoId)&&result.Items.Any(x=>x.ItemId==19&&x.ItemData==$"{result.Vehicle.AutoId}_0"),$"package {id} actual vehicle and its matching key persisted");
                if(def.SimMin>0){var simItem=result.Items.Single(x=>x.ItemId==271);int num=int.Parse(simItem.ItemData);Check(num>=def.SimMin&&num<=def.SimMax&&db.ItemsData.Count(x=>x.ItemId==271&&x.ItemData==simItem.ItemData)==1,$"package {id} unique SIM in original range");}
                cash=result.Cash;rb=result.Rb;unique=result.Unique;rank=result.Rank;vipDate=result.VipDate;level=result.Level;exp=result.Exp;earned=result.Earned;licenses=result.Licenses;
            }
            Check(!Buy(4,maxCars:3).Applied&&Cars()==3&&PersistedRb()==rb,"persisted garage capacity checked after previous packages");
            int expectedRb=rb-100;
            var packageConcurrent=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return Buy(5,conn:conn);})));
            Check(packageConcurrent.Count(x=>x.Applied)==1&&PersistedRb()==expectedRb,"concurrent stale package requests cannot double charge/grant");
        }
        finally
        {
            db.ItemsData.Where(i=>i.DataId==WarehouseStore.LocationName(uuid)).Delete();db.Vehicles.Where(v=>v.Holder==holder).Delete();
            db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==uuid).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");string login=tag+"Case",holder=tag+"CasePlayer";
        db.Execute("INSERT INTO characters(firstname,lastname,money,lvl,exp,earnedmoney,licenses,SelectedQuest,biz) VALUES (@name,'Tester',1000,3,2,0,'[false,false,false,false,false,false,false,false,false]','','[]')",new DataParameter("name",holder));
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");var acc=NewAccount(login,login+"@example.invalid");acc.Character1=uuid;acc.Redbucks=100;db.Insert(acc);
        var source=new ItemsData{DataId="char_"+uuid,Location="inventory",SlotId=0,ItemId=253,ItemCount=9,ItemData=""};source.AutoId=db.InsertWithInt32Identity(source);
        string round=Guid.NewGuid().ToString("N");int sim=Random.Shared.Next(100000000,999999999);
        var prizes=new[]{new CasePrize{Kind="cash",Amount=50,Bonus=true,CaseId=3},new CasePrize{Kind="rb",Amount=10,CaseId=3},
            new CasePrize{Kind="item",Target=220,Amount=1,Data="Casco",Sell=30,CaseId=3},new CasePrize{Kind="sim",Amount=sim,Sell=20,CaseId=3},
            new CasePrize{Kind="exp",Amount=30,Sell=8,CaseId=3},new CasePrize{Kind="license",Target=4,Amount=1,Sell=19,CaseId=3},
            new CasePrize{Kind="vip",Target=3,Amount=7,Sell=21,CaseId=3},new CasePrize{Kind="item",Target=256,Amount=2,Sell=40,CaseId=3}};
        int cash=1000,rb=100,level=3,exp=2,rank=0;ulong earned=0;DateTime vip=now;var licenses=Enumerable.Repeat(false,9).ToList();
        CaseClaim Claim(int idx,bool sell=false,string id=null,IEnumerable<int> reserved=null,ServerBD conn=null)=>CaseRewardStore.Claim(conn??db,login,uuid,id??round,idx,sell,cash,rb,level,exp,earned,rank,vip,licenses,_=>1,reserved??Array.Empty<int>(),now);
        void Publish(CaseClaim c){cash=c.Cash;rb=c.Rb;level=c.Level;exp=c.Exp;rank=c.Rank;earned=c.Earned;vip=c.VipDate;licenses=c.Licenses;}
        int Remaining()=>db.ItemsData.Single(i=>i.AutoId==source.AutoId).ItemCount.Value;
        int Pending()=>CaseRewardStore.Pending(db,uuid).Count;
        try
        {
            Check(!CaseRewardStore.Open(db,login,uuid,round,source,254,prizes,now)&&Remaining()==9&&Pending()==0,"wrong case item cannot create reward receipt");
            var fail=tag+"_case_open";
            db.Execute($"CREATE TRIGGER {fail} BEFORE INSERT ON case_rewards FOR EACH ROW BEGIN IF NEW.reward_index=1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced opening failure'; END IF; END");
            try{bool openFailed=false;try{CaseRewardStore.Open(db,login,uuid,round,source,253,prizes,now);}catch(Exception){openFailed=true;}Check(openFailed&&Remaining()==9&&Pending()==0,"failed receipt creation rolls back all receipts and case consumption");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            Check(CaseRewardStore.Open(db,login,uuid,round,source,253,prizes,now)&&Remaining()==1&&Pending()==8,"case consumption and all eight prize receipts commit together");
            Check(!CaseRewardStore.Open(db,login,uuid,Guid.NewGuid().ToString("N"),source,253,new[]{prizes[0]},now)&&Pending()==8,"pending round blocks a competing opening");
            Check(!Claim(0,id:Guid.NewGuid().ToString("N")).Applied&&!Claim(8).Applied&&Pending()==8,"wrong round and out-of-range claim cannot grant");
            Check(!PurchaseStore.BuyItem(db,login,uuid,cash,rb,null,null,0,10,false,271,1,1,sim.ToString(),Array.Empty<int>()).Applied,"pending case SIM is reserved against paid purchase");
            Check(!Claim(0,reserved:Enumerable.Range(0,short.MaxValue+1)).Applied&&Pending()==8&&db.Characters.Single(c=>c.Uuid==uuid).Money==1000,"bonus capacity failure leaves cash reward pending and uncredited");
            var failClaim=tag+"_case_claim";
            db.Execute($"CREATE TRIGGER {failClaim} BEFORE UPDATE ON case_rewards FOR EACH ROW BEGIN IF NEW.claimed=1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced claim failure'; END IF; END");
            try{bool claimFailed=false;try{Claim(0);}catch(Exception){claimFailed=true;}Check(claimFailed&&Pending()==8&&db.Characters.Single(c=>c.Uuid==uuid).Money==1000&&!db.ItemsData.Any(i=>i.DataId==WarehouseStore.LocationName(uuid)),"receipt transition failure rolls back cash and free case reward");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {failClaim}");}
            var c0=Claim(0);Check(c0.Applied&&c0.Cash==1050&&c0.Items.Single().ItemId==250&&Pending()==7,"cash and bonus item settle once");Publish(c0);
            Check(Claim(0).Already&&db.Characters.Single(c=>c.Uuid==uuid).Money==1050,"replayed reward already settled, no duplicate cash");
            var c1=Claim(1);Check(c1.Applied&&c1.Rb==110,"virtual RB award persisted");Publish(c1);
            var c2=Claim(2);Check(c2.Applied&&c2.Items.Single().ItemId==220&&c2.Items.Single().ItemData=="Casco","car coupon exact metadata persisted");Publish(c2);
            var c3=Claim(3);Check(c3.Applied&&c3.Items.Single().ItemId==271&&c3.Items.Single().ItemData==sim.ToString(),"reserved SIM is issued with exact number");Publish(c3);
            var c4=Claim(4);Check(c4.Applied&&c4.Level==4&&c4.Exp==16&&db.Characters.Single(c=>c.Uuid==uuid).Exp==16,"XP receipt settles with REGAL threshold and persisted remainder");Publish(c4);
            var c5=Claim(5);Check(c5.Applied&&c5.Licenses[4],"license receipt settles");Publish(c5);
            var c6=Claim(6);Check(c6.Applied&&c6.Rank==3&&c6.VipDate==now.AddDays(7),"VIP receipt settles");Publish(c6);
            var c7=Claim(7,true);Check(c7.Applied&&c7.Rb==rb+40&&c7.Items.Count==0&&Pending()==0,"sale grants only authoritative receipt price");Publish(c7);
            var row=db.ItemsData.Single(i=>i.AutoId==source.AutoId);var second=Guid.NewGuid().ToString("N");
            Check(CaseRewardStore.Open(db,login,uuid,second,row,253,new[]{prizes[0]},now)&&!db.ItemsData.Any(i=>i.AutoId==source.AutoId),"last case consumed and new round allowed after settlement");
            Check(!Claim(0,id:round).Applied,"old round cannot settle new prize");
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return Claim(0,id:second,conn:conn);})));
            Check(race.Count(x=>x.Applied)==1&&Pending()==0&&db.Characters.Single(c=>c.Uuid==uuid).Money==cash+50,"concurrent receipt confirmation only credits once");
        }
        finally
        {
            db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid).Delete();db.ItemsData.Where(i=>i.DataId==WarehouseStore.LocationName(uuid)||i.DataId=="char_"+uuid).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==uuid).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");string login=tag+"Creator",other=tag+"Creator2",first="Z"+Guid.NewGuid().ToString("N").Substring(0,12).Replace('0','a').Replace('1','b').Replace('2','c').Replace('3','d').Replace('4','e').Replace('5','f').Replace('6','g').Replace('7','h').Replace('8','i').Replace('9','j'),last="Verifier";
        var a1=NewAccount(login,login+"@example.invalid");a1.Redbucks=3000;a1.Characters="[-1,-2,-2,-2,-2,-2]";
        var a2=NewAccount(other,other+"@example.invalid");a2.Redbucks=3000;db.Insert(a1);db.Insert(a2);
        Customizations Look(int uuid=0,sbyte gender=1)=>new(){Uuid=uuid,Gender=gender,Parents="{}",Features="[]",Appearance="[]",Hair="{}",Tattoos="{}",Eyec=1,Iscreated=1};
        Characters Character(string f,string l)=>new(){Firstname=f,Lastname=l,Gender=1,Money=1000,Bank=0,Lvl=0,Exp=0,SelectedQuest="",Biz="[]",PetName="null",WeddingName="",MissionTask="{}",BanMPReason="",BanCrimeReason="",FractionTasksData="[]"};
        var clothes=new[]{(0,-12,"3_1_True"),(5,-11,"0_0_True"),(9,-4,"1_1_True"),(13,-6,"1_0_True")};
        int uuid=0,bank=0,otherUuid=0,otherBank=0,raceUuid=0,raceBank=0,bagId=0,noteItem=0;
        CreatorCreation New(string owner,int slot=0,bool merger=false,string f=null,string l=null)=>CreatorStore.Create(db,owner,slot,merger,Character(f??first,l??last),Look(),clothes);
        int RB()=>db.Accounts.Single(x=>x.Login==login).Redbucks;
        try
        {
            Check(CreatorStore.ValidName("Artem","Hayes")&&!CreatorStore.ValidName("",last)&&!CreatorStore.ValidName("null",last)&&!CreatorStore.ValidName("Bad_Name",last)&&!CreatorStore.ValidName(new string('A',25),last),"character names validate ASCII components and length");
            Check(CreatorInputRules.Face(0,21,0.5f,0.3f,new float[20])&&!CreatorInputRules.Face(46,21,0.5f,0.3f,new float[20])&&!CreatorInputRules.Face(0,21,float.NaN,0,new float[20]),"creator parents and finite values validated");
            Check(CreatorInputRules.Overlay(255,100,0)&&CreatorInputRules.Overlay(1,100,0)&&!CreatorInputRules.Overlay(1,99,0)&&!CreatorInputRules.Overlay(256,0,0)&&!CreatorInputRules.Hair(new int[8]),"creator overlay and array bounds validated");
            Check(CreatorInputRules.Outfit(true,0,3,1)&&!CreatorInputRules.Outfit(true,0,999,1)&&CreatorInputRules.Outfit(false,3,13,0),"starter outfit enforces creator allowlist");
            Check(New(login,-1)==null&&New(login,2)==null&&New(login,3,false)==null,"out of range, disabled and non-merger slots refused");
            var createFail=tag+"_creator_clothes";
            db.Execute($"CREATE TRIGGER {createFail} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.item_id=-11 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced creator failure'; END IF; END");
            try{bool clothingFailed=false;try{New(login);}catch(Exception){clothingFailed=true;}
                Check(clothingFailed&&!db.Characters.Any(x=>x.Firstname==first&&x.Lastname==last)&&!db.Money.Any(x=>x.Holder==first+"_"+last)&&db.Accounts.Single(x=>x.Login==login).Character1==-1,"failed starter item rolls back bank character appearance and slot");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {createFail}");}
            var created=New(login);uuid=created.Uuid;bank=created.Bank;
            Check(uuid>0&&bank>0&&db.Accounts.Single(x=>x.Login==login).Character1==uuid&&db.Characters.Single(x=>x.Uuid==uuid).Bank==bank&&db.Money.Single(x=>x.Id==bank).Holder==first+"_"+last&&db.Customization.Single(x=>x.Uuid==uuid).Iscreated==1&&created.Clothes.Count==4,"character bank starter clothes appearance and slot committed together");
            Check(New(login,0)==null&&New(other,0,false,first,"VerIfier")==null&&db.Accounts.Single(x=>x.Login==other).Character1==-1,"occupied slot and case-insensitive duplicate name rejected");
            string extraLast="Extra";var extra=New(login,3,true,first,extraLast);otherUuid=extra.Uuid;otherBank=extra.Bank;
            Check(otherUuid>0&&System.Text.Json.JsonSerializer.Deserialize<int[]>(db.Accounts.Single(x=>x.Login==login).Characters)[0]==otherUuid,"unlocked merger slot persisted atomically");
            var nameRace=await Task.WhenAll(new[]{(login,1),(other,0)}.Select(p=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return CreatorStore.Create(conn,p.Item1,p.Item2,false,Character(first,"Race"),Look(),clothes);})));
            var winner=nameRace.Single(c=>c!=null);raceUuid=winner.Uuid;raceBank=winner.Bank;
            Check(nameRace.Count(c=>c!=null)==1&&db.Characters.Count(c=>c.Firstname==first&&c.Lastname=="Race")==1&&db.Money.Count(m=>m.Holder==first+"_Race"&&m.Type==1)==1,"concurrent accounts competing for one name create a single character and bank");
            Check(!CreatorStore.Purchase(db,other,uuid,3000,1000,now).Pending&&RB()==3000,"foreign owner cannot purchase editor");
            var purchaseFail=tag+"_creator_buy";
            db.Execute($"CREATE TRIGGER {purchaseFail} BEFORE INSERT ON creator_entitlements FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced entitlement failure'");
            try{bool entitlementFailed=false;try{CreatorStore.Purchase(db,login,uuid,3000,1000,now);}catch(Exception){entitlementFailed=true;}Check(entitlementFailed&&RB()==3000&&!CreatorStore.HasPending(db,login,uuid),"entitlement insertion failure does not charge RB");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {purchaseFail}");}
            var purchase=CreatorStore.Purchase(db,login,uuid,3000,1000,now);
            Check(purchase.Applied&&purchase.Pending&&purchase.Rb==2000&&RB()==2000&&CreatorStore.HasPending(db,login,uuid),"paid editor entitlement and RB debit atomic");
            var repeat=CreatorStore.Purchase(db,login,uuid,2000,1000,now);
            Check(!repeat.Applied&&repeat.Pending&&RB()==2000,"opening same paid editor does not charge twice");
            Check(!CreatorStore.Complete(db,other,uuid,1,Look(uuid))&&!CreatorStore.Complete(db,login,uuid,0,Look(uuid)),"foreign and unauthorized initial mode cannot edit existing appearance");
            // Preserve model-independent armour/backpack and every existing inventory/container item.
            string inventory="char_"+uuid,storage=WarehouseStore.LocationName(uuid);
            int armourId=db.InsertWithInt32Identity(new ItemsData{DataId=inventory,Location="accessories",SlotId=7,ItemId=-9,ItemCount=1,ItemData="79"});
            bagId=db.InsertWithInt32Identity(new ItemsData{DataId=inventory,Location="accessories",SlotId=8,ItemId=-5,ItemCount=1,ItemData="92_0_True"});
            int nested=db.InsertWithInt32Identity(new ItemsData{DataId="backpack_"+bagId,Location="backpack",SlotId=0,ItemId=-11,ItemCount=1,ItemData="194_0_True"});
            int carried=db.InsertWithInt32Identity(new ItemsData{DataId=inventory,Location="inventory",SlotId=4,ItemId=-12,ItemCount=1,ItemData="5_0_True"});
            int warehouseExisting=db.InsertWithInt32Identity(new ItemsData{DataId=storage,Location="warehouse",SlotId=3,ItemId=-4,ItemCount=1,ItemData="1_2_True"});
            var original=created.Clothes.ToArray();noteItem=original[0].AutoId;db.Insert(new Notes{ItemId=noteItem,Name="keepsake",Text="preserve"});
            var female=new[]{(0,-12,"5_0_False"),(5,-11,"0_1_False"),(9,-4,"0_0_False"),(13,-6,"1_0_False")};
            WardrobePlan Plan(bool gender,IEnumerable<int> reserved=null)=>new(){Gender=gender,Equipped=db.ItemsData.Where(r=>r.DataId==inventory&&r.Location=="accessories").ToList(),Starter=gender?clothes:female,Reserved=reserved??Array.Empty<int>()};
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,0)),"gender change requires a wardrobe plan, even with paid entitlement");
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),Plan(true)),"wardrobe plan must match target gender");
            var invalidStarter=Plan(false);invalidStarter.Starter=new[]{(5,-11,"999_0_False"),(9,-4,"0_0_False"),(13,-6,"1_0_False")};
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),invalidStarter)&&CreatorStore.HasPending(db,login,uuid),"arbitrary out-of-catalog starter outfit is refused");
            var stale=Plan(false);stale.Equipped=stale.Equipped.Skip(1).ToList();
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),stale)&&CreatorStore.HasPending(db,login,uuid),"stale equipped snapshot refuses gender change without consumption");
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),Plan(false,Enumerable.Range(0,short.MaxValue+1)))&&CreatorStore.HasPending(db,login,uuid)&&db.Characters.Single(c=>c.Uuid==uuid).Gender==1,"full warehouse keeps old appearance and paid entitlement");
            var failStarter=tag+"_wardrobe_clothes";
            db.Execute($"CREATE TRIGGER {failStarter} BEFORE INSERT ON items_data FOR EACH ROW BEGIN IF NEW.item_id=-11 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced wardrobe grant failure'; END IF; END");
            try{bool outfitFailed=false;try{CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),Plan(false));}catch(Exception){outfitFailed=true;}
                Check(outfitFailed&&CreatorStore.HasPending(db,login,uuid)&&original.All(r=>db.ItemsData.Single(z=>z.AutoId==r.AutoId).Location=="accessories"),"failed starter grant rolls back moves and entitlement");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {failStarter}");}
            var failEdit=tag+"_creator_edit";
            db.Execute($"CREATE TRIGGER {failEdit} BEFORE UPDATE ON creator_entitlements FOR EACH ROW BEGIN IF NEW.pending=0 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced edit failure'; END IF; END");
            try{bool editFailed=false;try{CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),Plan(false));}catch(Exception){editFailed=true;}
                Check(editFailed&&CreatorStore.HasPending(db,login,uuid)&&db.Customization.Single(x=>x.Uuid==uuid).Gender==1&&db.Characters.Single(x=>x.Uuid==uuid).Gender==1&&original.All(r=>db.ItemsData.Single(z=>z.AutoId==r.AutoId).Location=="accessories"),"appearance failure rolls back wardrobe and gender and retains paid entitlement");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {failEdit}");}
            var femalePlan=Plan(false);
            Check(CreatorStore.Complete(db,login,uuid,1,Look(uuid,0),femalePlan)&&!CreatorStore.HasPending(db,login,uuid)&&db.Characters.Single(x=>x.Uuid==uuid).Gender==0&&db.Customization.Single(x=>x.Uuid==uuid).Gender==0,"paid appearance gender starter and wardrobe commit; entitlement consumed once");
            Check(femalePlan.Moves.Count==4&&femalePlan.Grants.Count==4&&original.All(r=>{var after=db.ItemsData.Single(z=>z.AutoId==r.AutoId);return after.DataId==storage&&after.Location=="warehouse"&&after.ItemData==r.ItemData&&after.ItemCount==r.ItemCount;}),"original equipped clothing preserved by SQL identity, quantity and metadata");
            Check(db.Notes.Any(n=>n.ItemId==noteItem&&n.Text=="preserve")&&db.ItemsData.Single(z=>z.AutoId==warehouseExisting).SlotId==3,"item notes retained and occupied warehouse slot protected");
            Check(db.ItemsData.Single(z=>z.AutoId==bagId).Location=="accessories"&&db.ItemsData.Single(z=>z.AutoId==armourId).ItemData=="79"&&db.ItemsData.Single(z=>z.AutoId==nested).DataId=="backpack_"+bagId&&db.ItemsData.Single(z=>z.AutoId==carried).Location=="inventory","backpack armour nested and carried property unchanged");
            Check(femalePlan.Grants.All(r=>r.ItemData.EndsWith("_False")&&db.ItemsData.Any(z=>z.AutoId==r.AutoId&&z.Location=="accessories")),"complete validated new-gender starter outfit persisted");
            Check(!CreatorStore.Complete(db,login,uuid,1,Look(uuid,1))&&db.Customization.Single(x=>x.Uuid==uuid).Gender==0,"replayed paid edit rejected");
            Check(CreatorStore.Complete(db,login,uuid,2,Look(uuid,1),Plan(true))&&RB()==2000,"explicit server admin edit has no paid debit");
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return CreatorStore.Purchase(conn,login,uuid,2000,1000,now);})));
            Check(race.Count(x=>x.Applied)==1&&RB()==1000&&CreatorStore.HasPending(db,login,uuid),"concurrent paid editor requests charge once");
        }
        finally
        {
            db.GetTable<CreatorEntitlement>().Where(x=>x.Uuid==uuid||x.Uuid==otherUuid||x.Uuid==raceUuid).Delete();db.Customization.Where(x=>x.Uuid==uuid||x.Uuid==otherUuid||x.Uuid==raceUuid).Delete();
            db.Notes.Where(x=>x.ItemId==noteItem).Delete();db.ItemsData.Where(x=>x.DataId=="char_"+uuid||x.DataId=="char_"+otherUuid||x.DataId=="char_"+raceUuid||x.DataId==WarehouseStore.LocationName(uuid)||x.DataId=="backpack_"+bagId).Delete();db.Characters.Where(x=>x.Uuid==uuid||x.Uuid==otherUuid||x.Uuid==raceUuid).Delete();
            db.Money.Where(x=>x.Id==bank||x.Id==otherBank||x.Id==raceBank).Delete();db.Accounts.Where(x=>x.Login==login||x.Login==other).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");string first="Rename"+Guid.NewGuid().ToString("N").Substring(0,8).Replace('0','a').Replace('1','b').Replace('2','c').Replace('3','d').Replace('4','e').Replace('5','f').Replace('6','g').Replace('7','h').Replace('8','i').Replace('9','j'),oldName=first+"_Old",newName=first+"_New",login=tag+"Rename";
        int MakeCharacter(string last,int rank=0)
        {
            db.Execute("INSERT INTO characters(firstname,lastname,money,lvl,adminlvl,SelectedQuest,biz) VALUES (@first,@last,1000,3,@rank,'','[]')",new DataParameter("first",first),new DataParameter("last",last),new DataParameter("rank",rank));return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int uuid=MakeCharacter("Old"),spouse=MakeCharacter("Spouse"),duplicate=MakeCharacter("Taken"),other=MakeCharacter("Other",9);
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uuid;account.Redbucks=3000;db.Insert(account);
        int bank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=oldName,Balance=420});
        int veh=db.InsertWithInt32Identity(new Vehicles{Number="R"+Guid.NewGuid().ToString("N")[..7],Holder=oldName,Model="Komoda",Health=1000,Fuel=100,Components="{}",Tag="null"});
        int escrowVeh=db.InsertWithInt32Identity(new Vehicles{Number="S"+Guid.NewGuid().ToString("N")[..7],Holder=oldName+"_Auction",Model="Neon",Health=1000,Fuel=100,Components="{}",Tag="null"});
        int biz=1000000+Random.Shared.Next(100000);string house=(2000000+Random.Shared.Next(100000)).ToString(),room=(3000000+Random.Shared.Next(100000)).ToString();
        db.Insert(new Businesses{Id=biz,Owner=oldName,Sellprice=1,Type=1,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=bank,Orders="[]"});
        db.Insert(new Houses{Id=house,Owner=oldName,Type=0,Position="{}",Price=100,Garage=0,Bank=bank,Roommates="{}"});
        string permissions="{\"isFurniture\":true,\"isPark\":false,\"Date\":\"2026-12-28T00:00:00\"}";
        db.Insert(new Houses{Id=room,Owner="Another_Owner",Type=0,Position="{}",Price=100,Garage=0,Bank=bank,Roommates="{\""+oldName+"\":"+permissions+"}"});
        db.Insert(new Fracranks{Uuid=uuid,Name=oldName,Id=1,Rank=1,Date=now,Avatar="",Access="[]",@lock="[]",Time="{}",Tasks="[]",LastLoginDate=now});
        db.Insert(new Orgranks{Uuid=uuid,Name=oldName,Id=1,Rank=1,Date=now,Avatar="",Access="[]",@lock="[]",Time="{}",Tasks="[]",LastLoginDate=now});
        db.Insert(new Friends{First=oldName,Second=first+"_Spouse",Fullname=true});
        db.Insert(new Friends{First=first+"_Other",Second=oldName,Fullname=false});
        db.Characters.Where(c=>c.Uuid==spouse).Set(c=>c.WeddingUUID,uuid).Set(c=>c.WeddingName,oldName).Update();
        var scope=new RenameScope{Vehicles=new[]{veh},Businesses=new[]{biz},Banks=new[]{bank},Houses=new[]{house},Roommates=new[]{room}};
        int Rb()=>db.Accounts.Single(a=>a.Login==login).Redbucks;
        string Holder()=>db.Vehicles.Single(v=>v.AutoId==veh).Holder;
        string Name()=>db.Characters.Single(c=>c.Uuid==uuid).Lastname;
        RenameResult Rename(string name,int current=3000,int price=800,RenameScope expected=null,ServerBD conn=null)=>RenameStore.Change(conn??db,login,uuid,oldName,name,current,price,0,0,expected??scope);
        try
        {
            Check(!RenameStore.ValidName("Bad_Name_Extra")&&!RenameStore.ValidName("A_B")&&RenameStore.ValidName(newName),"server rename validates exact name components");
            Check(!Rename(first+"_Taken").Applied&&Rb()==3000&&Holder()==oldName,"duplicate name cannot charge or change ownership");
            Check(!Rename(newName,current:2000).Applied&&!Rename(newName,price:4000).Applied&&!Rename(newName,expected:new RenameScope()).Applied&&Rb()==3000,"stale or insufficient RB and stale asset cache reject rename");
            Check(!RenameStore.Change(db,login,other,first+"_Other",first+"_Admin",3000,800,0,0).Applied,"foreign character rename refused");
            Check(!RenameStore.Change(db,null,other,first+"_Other",first+"_Admin",0,0,5,uuid).Applied,"offline administrator cannot rename higher-ranked target");
            var failRename=tag+"_rename";
            db.Execute($"CREATE TRIGGER {failRename} BEFORE UPDATE ON accounts FOR EACH ROW BEGIN IF NEW.redbucks<OLD.redbucks THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced rename debit failure'; END IF; END");
            try{bool renameFailed=false;try{Rename(newName);}catch(Exception){renameFailed=true;}
                Check(renameFailed&&Rb()==3000&&Name()=="Old"&&Holder()==oldName&&db.Houses.Single(h=>h.Id==room).Roommates.Contains(oldName)&&db.Money.Single(m=>m.Id==bank).Holder==oldName,"failed debit rolls back name, ownership and related references");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {failRename}");}
            var requests=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return Rename(newName,conn:conn);})));
            Check(requests.Count(r=>r.Applied)==1&&Rb()==2200&&Name()=="New","concurrent rename debits once and commits identity");
            Check(Holder()==newName&&db.Businesses.Single(b=>b.Id==biz).Owner==newName&&db.Houses.Single(h=>h.Id==house).Owner==newName&&db.Money.Single(m=>m.Id==bank).Holder==newName&&db.Money.Single(m=>m.Id==bank).Balance==420,"vehicle business house and bank ownership preserved");
            var json=db.Houses.Single(h=>h.Id==room).Roommates;using var doc=System.Text.Json.JsonDocument.Parse(json);var elem=doc.RootElement.GetProperty(newName);
            Check(elem.GetProperty("isFurniture").GetBoolean()&&!elem.GetProperty("isPark").GetBoolean()&&!json.Contains(oldName),"roommate key replaced without changing permissions");
            Check(db.Fracranks.Single(r=>r.Uuid==uuid).Name==newName&&db.Orgranks.Single(r=>r.Uuid==uuid).Name==newName&&db.Characters.Single(c=>c.Uuid==spouse).WeddingName==newName&&db.Friends.Count(f=>f.First==newName||f.Second==newName)==2,"membership, spouse and both friend reference sides persist");
            Check(db.Vehicles.Single(v=>v.AutoId==escrowVeh).Holder==oldName+"_Auction","active auction escrow holder remains stable");
            Check(!Rename(newName,current:2200).Applied&&Rb()==2200,"replayed old name cannot charge again");
            db.Friends.Insert(()=>new Friends{First=first+"_Blocked",Second=first+"_Other",Fullname=true});
            Check(!RenameStore.Change(db,null,uuid,newName,first+"_Blocked",0,0,9,other).Applied,"stale friend links under proposed new name reject rename");
            var admin=RenameStore.Change(db,null,uuid,newName,first+"_Final",0,0,9,other);
            Check(admin.Applied&&Rb()==2200&&Name()=="Final"&&Holder()==first+"_Final","authorized free offline rename preserves ownership without RB debit");
            Check(!RenameStore.Change(db,login,uuid,first+"_Final","Another_Surname",2200,0,0,0).Applied,"no standalone free character rename without authorization");
            Check(!RenameStore.Change(db,login,uuid,first+"_Final",first+"_Married",2200,0,0,uuid).Applied&&Rb()==2200&&Name()=="Final","free wedding rename is no longer an independent operation");
        }
        finally
        {
            db.Friends.Where(f=>f.First.StartsWith(first)||f.Second.StartsWith(first)).Delete();db.Fracranks.Where(r=>r.Uuid==uuid).Delete();db.Orgranks.Where(r=>r.Uuid==uuid).Delete();
            db.Houses.Where(h=>h.Id==house||h.Id==room).Delete();db.Businesses.Where(b=>b.Id==biz).Delete();db.Vehicles.Where(v=>v.AutoId==veh||v.AutoId==escrowVeh).Delete();db.Money.Where(m=>m.Id==bank).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==uuid||c.Uuid==spouse||c.Uuid==duplicate||c.Uuid==other).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_Sim",foreign=tag+"_ForeignSim";
        int MakeChar(string last,int sim)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,sim,money,SelectedQuest,biz) VALUES (@name,@last,@sim,1000,'','[]')",
                new DataParameter("name",tag),new DataParameter("last",last),new DataParameter("sim",sim));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int uid=MakeChar("Sim",-1),other=MakeChar("Other",-1);
        string name="char_"+uid,otherName="char_"+other;
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uid;db.Insert(account);
        var account2=NewAccount(foreign,foreign+"@example.invalid");account2.Character1=other;db.Insert(account2);
        int start=Random.Shared.Next(200000000,900000000),aSim=start,bSim=start+1,cSim=start+2,duplicate=start+3;
        ItemsData Grant(int number,int slot,string owner=null,string raw=null)
        {
            var row=new ItemsData{DataId=owner??name,Location="inventory",SlotId=(short)slot,ItemId=271,ItemCount=1,ItemData=raw??number.ToString()};
            row.AutoId=db.InsertWithInt32Identity(row);return row;
        }
        int Installed()=>db.Characters.Single(c=>c.Uuid==uid).Sim.Value;
        int NumRows(int number)=>db.ItemsData.Count(i=>i.ItemId==271&&i.ItemData==number.ToString());
        string fault=tag+"_sim_fault";
        try
        {
            var first=Grant(aSim,0);
            Check(!SimStore.Install(db,foreign,uid,-1,first).Applied&&Installed()==-1,"foreign login cannot install SIM from another inventory");
            Check(!SimStore.Install(db,login,uid,1234,first).Applied&&NumRows(aSim)==1,"stale installed SIM rejects request");
            var installed=SimStore.Install(db,login,uid,-1,first);
            Check(installed.Applied&&installed.After==null&&Installed()==aSim&&NumRows(aSim)==0,"first SIM install consumes exact item row and installs number atomically");
            Check(!SimStore.Install(db,login,uid,-1,first).Applied&&Installed()==aSim,"replay of consumed SIM denied");
            var second=Grant(bSim,1);
            var collision=Grant(bSim,0,otherName,"0"+bSim);
            Check(!SimStore.Install(db,login,uid,aSim,second).Applied&&Installed()==aSim,"legacy zero-prefixed duplicate SIM is not assigned");
            db.ItemsData.Where(i=>i.AutoId==collision.AutoId).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF NEW.sim != OLD.sim THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced SIM failure'; END IF; END");
            try{bool simFailed=false;try{SimStore.Install(db,login,uid,aSim,second);}catch(Exception){simFailed=true;}
                Check(simFailed&&Installed()==aSim&&NumRows(bSim)==1&&NumRows(aSim)==0,"failed character update rolls SIM card swap back");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var swapped=SimStore.Install(db,login,uid,aSim,second);
            Check(swapped.Applied&&Installed()==bSim&&swapped.After.AutoId==second.AutoId&&swapped.After.ItemData==aSim.ToString()&&NumRows(aSim)==1&&NumRows(bSim)==0,
                "SIM swap preserves exact item identity and returns old number");
            Check(!SimStore.Remove(db,login,uid,bSim,1).Applied&&Installed()==bSim,"occupied slot rejects SIM extraction");
            var extracted=SimStore.Remove(db,login,uid,bSim,2);
            Check(extracted.Applied&&Installed()==-1&&extracted.After.SlotId==2&&NumRows(bSim)==1,"SIM extraction atomically creates new exact inventory item");
            Check(!SimStore.Remove(db,login,uid,bSim,3).Applied&&NumRows(bSim)==1,"extraction replay refused");
            var reserved=Grant(112,4);
            Check(!SimStore.Install(db,login,uid,-1,reserved).Applied&&Installed()==-1,"fixed service number cannot be installed");
            var results=await Task.WhenAll(new[]{name,otherName}.Select(n=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return InventoryBatchStore.Apply(conn,new[]{new InventorySlotChange{After=new ItemsData{DataId=n,Location="inventory",SlotId=5,ItemId=271,ItemCount=1,ItemData=cSim.ToString()}}},271,cSim.ToString(),1);}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            })));
            Check(results.Count(x=>x)==1&&NumRows(cSim)==1,"same SIM competing legacy inventory grants share durable mutex");
            var alias=Grant(duplicate,6,otherName,"0"+duplicate);
            using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted))
                Check(!PurchaseStore.LockIdentifier(db,271,duplicate.ToString()),"paid path rejects existing zero-prefixed identifier");
            using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted))
                Check(!PurchaseStore.LockIdentifier(db,271,"99999999"),"paid path rejects fixed service identifier without charging");
            var rewardRound=Guid.NewGuid().ToString("N");
            db.Insert(new CaseRewardRow{RoundId=rewardRound,Index=0,Uuid=uid,Sim=duplicate+1,Payload="{}",Created=now});
            Check(!InventoryBatchStore.Apply(db,new[]{new InventorySlotChange{After=new ItemsData{DataId=name,Location="inventory",SlotId=7,ItemId=271,ItemCount=1,ItemData=(duplicate+1).ToString()}}},271,(duplicate+1).ToString(),1),
                "legacy grant cannot collide with pending case SIM");
            db.GetTable<CaseRewardRow>().Where(r=>r.RoundId==rewardRound).Delete();
            using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted))
                Check(WarehouseStore.Insert(db,uid,271,1,duplicate.ToString(),Array.Empty<int>())==null,"ordinary warehouse grant shares SIM uniqueness with legacy aliases");
            var imported=db.Characters.Single(c=>c.Uuid==uid);imported.Uuid=0;imported.Lastname="ImportedSim";
            var candidates=new Queue<int>(new[]{aSim,duplicate+2});
            int importedUuid=SimStore.CreateImported(db,imported,()=>candidates.Count>0?candidates.Dequeue():-1);
            Check(importedUuid>0&&db.Characters.Single(c=>c.Uuid==importedUuid).Sim==duplicate+2&&NumRows(aSim)==1,"merger chooses next free SIM without overwriting existing item holder");
            db.Characters.Where(c=>c.Uuid==importedUuid).Delete();
            var importedItem=new ItemsData{DataId=name,Location="inventory",SlotId=8,ItemId=271,ItemCount=1,ItemData=aSim.ToString()};
            Check(SimStore.ImportItem(db,importedItem,()=>duplicate+3)>0&&importedItem.ItemData==(duplicate+3).ToString()&&NumRows(aSim)==1&&NumRows(duplicate+3)==1,
                "imported physical SIM collision remaps explicitly without duplicating local number");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.ItemsData.Where(i=>i.DataId==name||i.DataId==otherName).Delete();
            db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uid||r.Uuid==other).Delete();
            db.Accounts.Where(a=>a.Login==login||a.Login==foreign).Delete();db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string plate="P"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
        string owner=tag+"_plate";
        string name="warehouse_7654321";
        var plateVehicle=new Vehicles{Number=plate.ToLowerInvariant(),Holder=owner,Model="adder",Health=1000,Fuel=100,Components="{}",Tag="null"};
        int id=db.InsertWithInt32Identity(plateVehicle);
        try
        {
            using(var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted))
                Check(WarehouseStore.Insert(db,7654321,272,1,plate,Array.Empty<int>())==null,"warehouse plate grant must reject case-insensitive installed vehicle collision");
            Check(!InventoryBatchStore.Apply(db,new[]{new InventorySlotChange{After=new ItemsData{DataId=name,Location="warehouse",SlotId=0,ItemId=272,ItemCount=1,ItemData=plate}}},272,plate,1),"legacy plate grant must reject installed vehicle collision");
            var free="Q"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            Check(!InventoryBatchStore.Apply(db,new[]{new InventorySlotChange{After=new ItemsData{DataId=name,Location="warehouse",SlotId=1,ItemId=272,ItemCount=2,ItemData=free}}},272,free,2),"stacked unique plates must not be minted");
            Vehicles Candidate()=>new Vehicles{Holder=owner,Model="adder",Health=1000,Fuel=100,Components="{}",Tag="null"};
            var candidates=new Queue<string>(new[]{plate,free});
            var created=Candidate();
            Check(PlateStore.Create(db,created,()=>candidates.Count>0?candidates.Dequeue():null)>0&&created.Number==free,"vehicle creation skips occupied canonical plate and persists candidate under mutex");
            var reserved="R"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            ItemsData Grant()=>new ItemsData{DataId=name,Location="warehouse",SlotId=2,ItemId=272,ItemCount=1,ItemData=reserved};
            var racing=await Task.WhenAll(Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PlateStore.Create(conn,Candidate(),()=>reserved)>0;}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }),Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return InventoryBatchStore.Apply(conn,new[]{new InventorySlotChange{After=Grant()}},272,reserved,1);}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }));
            Check(racing.Count(x=>x)==1&&PurchaseStore.CountPlateVehicles(db,reserved)+PurchaseStore.CountPlateItems(db,reserved)==1,"concurrent vehicle and physical plate item share one durable reservation");
            var replacement="S"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            var imported=Grant();imported.SlotId=3;imported.ItemData=plate.ToLowerInvariant();
            Check(PlateStore.ImportItem(db,imported,()=>replacement)>0&&imported.ItemData==replacement,"imported colliding plate receives explicit replacement");
            var fresh="T"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            var bad=Candidate();bad.Model=null;
            bool plateFailed=false;try{PlateStore.Create(db,bad,()=>fresh);}catch(Exception){plateFailed=true;}
            Check(plateFailed&&PurchaseStore.CountPlateVehicles(db,fresh)==0&&PurchaseStore.CountPlateItems(db,fresh)==0,"failed vehicle insert rolls back durable allocation");
            Check(PlateStore.Create(db,Candidate(),()=>fresh)>0,"rolled-back plate remains available");

        }
        finally
        {
            db.ItemsData.Where(i=>i.DataId==name).Delete();
            db.Vehicles.Where(v=>v.Holder==owner).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_PlateSwap",foreign=tag+"_ForeignPlate";
        int MakePlateChar(string surname)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,sim,money,SelectedQuest,biz) VALUES (@name,@last,-1,100000,'','[]')",
                new DataParameter("name",tag),new DataParameter("last",surname));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int uid=MakePlateChar("PlateSwap"),other=MakePlateChar("OtherPlate");
        string name="char_"+uid,otherName="char_"+other,holder=tag+"_PlateSwap";
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uid;db.Insert(account);
        var account2=NewAccount(foreign,foreign+"@example.invalid");account2.Character1=other;db.Insert(account2);
        string oldPlate="U"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
        string newPlate="V"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
        var car=new Vehicles{Number=oldPlate,Holder=holder,Model="adder",Health=1000,Fuel=100,Components="{}",Tag="null"};
        car.AutoId=db.InsertWithInt32Identity(car);
        var plateItem=new ItemsData{DataId=name,Location="fastSlots",SlotId=0,ItemId=272,ItemCount=1,ItemData=newPlate};
        plateItem.AutoId=db.InsertWithInt32Identity(plateItem);
        string Number()=>db.Vehicles.Single(v=>v.AutoId==car.AutoId).Number;
        string ItemNumber()=>db.ItemsData.Single(i=>i.AutoId==plateItem.AutoId).ItemData;
        string fault=tag+"_plate_swap_fault";
        try
        {
            Check(PlateStore.SwapItem(db,foreign,uid,car.AutoId,holder,oldPlate,plateItem)==null,"foreign account cannot swap another character's plate");
            Check(PlateStore.SwapItem(db,login,uid,car.AutoId,holder+"X",oldPlate,plateItem)==null,"foreign vehicle holder is rejected");
            Check(PlateStore.SwapItem(db,login,uid,car.AutoId,holder,newPlate,plateItem)==null,"stale vehicle number is rejected");
            var dup=new ItemsData{DataId=otherName,Location="inventory",SlotId=0,ItemId=272,ItemCount=1,ItemData=newPlate.ToLowerInvariant()};
            dup.AutoId=db.InsertWithInt32Identity(dup);
            Check(PlateStore.SwapItem(db,login,uid,car.AutoId,holder,oldPlate,plateItem)==null&&Number()==oldPlate,"legacy case-insensitive duplicate plate cannot be installed");
            db.ItemsData.Where(i=>i.AutoId==dup.AutoId).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON vehicles FOR EACH ROW BEGIN IF NEW.number != OLD.number THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced plate swap failure'; END IF; END");
            try
            {
                bool plateFailed=false;try{PlateStore.SwapItem(db,login,uid,car.AutoId,holder,oldPlate,plateItem);}catch(Exception){plateFailed=true;}
                Check(plateFailed&&Number()==oldPlate&&ItemNumber()==newPlate,"forced car update rollback returns neither duplicate nor lost plate");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var result=PlateStore.SwapItem(db,login,uid,car.AutoId,holder,oldPlate,plateItem);
            Check(result!=null&&result.AutoId==plateItem.AutoId&&result.ItemData==oldPlate&&Number()==newPlate&&ItemNumber()==oldPlate,"physical plate swap commits exact car and item identities together");
            Check(PlateStore.SwapItem(db,login,uid,car.AutoId,holder,oldPlate,plateItem)==null&&Number()==newPlate&&ItemNumber()==oldPlate,"stale swap replay cannot reverse or duplicate plate");
            Check(PurchaseStore.CountPlateVehicles(db,newPlate)==1&&PurchaseStore.CountPlateItems(db,oldPlate)==1,"one identifier of each kind after swap");
            var racing=await Task.WhenAll(Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PlateStore.SwapItem(conn,login,uid,car.AutoId,holder,newPlate,result)!=null;}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }),Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PlateStore.SwapItem(conn,login,uid,car.AutoId,holder,newPlate,result)!=null;}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }));
            Check(racing.Count(x=>x)==1&&Number()==oldPlate&&ItemNumber()==newPlate,"concurrent identical swap request commits once");
            string secondPlate="W"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            var secondCar=new Vehicles{Number=secondPlate,Holder=holder,Model="adder",Health=1000,Fuel=100,Components="{}",Tag="null"};
            secondCar.AutoId=db.InsertWithInt32Identity(secondCar);
            string Second()=>db.Vehicles.Single(v=>v.AutoId==secondCar.AutoId).Number;
            int PlateCash()=>db.Characters.Single(c=>c.Uuid==uid).Money.Value;
            bool Swap(string who= null,string first=null,int balance=100000,int secondId=0)=>PlateStore.SwapOwned(db,who??login,uid,holder,car.AutoId,first??oldPlate,secondId==0?secondCar.AutoId:secondId,secondPlate,balance);
            Check(!Swap(who:foreign)&&PlateCash()==100000,"foreign account cannot pay to exchange another owner's two plates");
            Check(!Swap(first:newPlate)&&!Swap(secondId:car.AutoId)&&PlateCash()==100000,"stale identity and same vehicle denied without debit");
            Check(!Swap(balance:99999)&&!Swap(balance:69000)&&PlateCash()==100000,"stale and insufficient cash denied");
            var dupCarPlate=new ItemsData{DataId=otherName,Location="inventory",SlotId=0,ItemId=272,ItemCount=1,ItemData=secondPlate.ToLowerInvariant()};
            dupCarPlate.AutoId=db.InsertWithInt32Identity(dupCarPlate);
            Check(!Swap()&&Number()==oldPlate&&Second()==secondPlate&&PlateCash()==100000,"physical duplicate blocks paid exchange");
            db.ItemsData.Where(i=>i.AutoId==dupCarPlate.AutoId).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON vehicles FOR EACH ROW BEGIN IF OLD.auto_id={secondCar.AutoId} AND NEW.number != OLD.number THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced second plate failure'; END IF; END");
            try
            {
                bool plateFailed=false;try{Swap();}catch(Exception){plateFailed=true;}
                Check(plateFailed&&Number()==oldPlate&&Second()==secondPlate&&PlateCash()==100000,"failed second plate update rolls both plates and fee back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var feeFault=tag+"_plate_fee_fault";
            db.Execute($"CREATE TRIGGER {feeFault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={uid} AND NEW.money != OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fee failure'; END IF; END");
            try
            {
                bool plateFailed=false;try{Swap();}catch(Exception){plateFailed=true;}
                Check(plateFailed&&Number()==oldPlate&&Second()==secondPlate&&PlateCash()==100000,"failed wallet debit rolls both number changes back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {feeFault}");}
            var paid=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PlateStore.SwapOwned(conn,login,uid,holder,car.AutoId,oldPlate,secondCar.AutoId,secondPlate,100000);}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            })));
            Check(paid.Count(x=>x)==1&&Number()==secondPlate&&Second()==oldPlate&&PlateCash()==30000,"concurrent paid swap commits exactly once and charges exactly 70000");
            Check(!Swap()&&PlateCash()==30000,"replayed paid swap cannot charge again");
            string assigned="X"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            Check(!PlateStore.AssignAdmin(db,car.AutoId,holder,secondPlate,newPlate)&&!PlateStore.AssignAdmin(db,car.AutoId,holder,secondPlate,oldPlate),"admin assignment rejects existing physical and vehicle identifiers");
            Check(!PlateStore.AssignAdmin(db,car.AutoId,holder+"X",secondPlate,assigned)&&!PlateStore.AssignAdmin(db,car.AutoId,holder,oldPlate,assigned),"admin assignment rejects stale holder and number");
            Check(!PlateStore.AssignAdmin(db,car.AutoId,holder,secondPlate,"TOO_LONG_9")&&Number()==secondPlate,"admin assignment validates plate length and format");
            Check(PlateStore.AssignAdmin(db,car.AutoId,holder,secondPlate,assigned)&&Number()==assigned&&PlateCash()==30000,"admin assignment commits free identifier without wallet debit");
            Check(!PlateStore.AssignAdmin(db,car.AutoId,holder,secondPlate,assigned)&&Number()==assigned,"admin stale replay refused");
            string newTarget="Y"+Guid.NewGuid().ToString("N").Substring(0,7).ToUpperInvariant();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON vehicles FOR EACH ROW BEGIN IF OLD.auto_id={car.AutoId} AND NEW.number != OLD.number THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced admin plate failure'; END IF; END");
            try
            {
                bool plateFailed=false;try{PlateStore.AssignAdmin(db,car.AutoId,holder,assigned,newTarget);}catch(Exception){plateFailed=true;}
                Check(plateFailed&&Number()==assigned&&PurchaseStore.CountPlateVehicles(db,newTarget)==0,"failed administrator assignment preserves old identifier");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var adminRace=await Task.WhenAll(Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return PlateStore.AssignAdmin(conn,car.AutoId,holder,assigned,newTarget);}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }),Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return InventoryBatchStore.Apply(conn,new[]{new InventorySlotChange{After=new ItemsData{DataId=otherName,Location="inventory",SlotId=0,ItemId=272,ItemCount=1,ItemData=newTarget}}},272,newTarget,1);}
                catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            }));
            Check(adminRace.Count(x=>x)==1&&PurchaseStore.CountPlateVehicles(db,newTarget)+PurchaseStore.CountPlateItems(db,newTarget)==1,"administrator assignment and item issuance serialize on same target");


        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.ItemsData.Where(i=>i.DataId==name||i.DataId==otherName).Delete();
            db.Vehicles.Where(v=>v.Holder==holder).Delete();
            db.Accounts.Where(a=>a.Login==login||a.Login==foreign).Delete();db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_Shop",otherLogin=tag+"_ShopOther",owner=tag+"_ShopOwner";
        int MakeShopChar(string surname,int cash=1000)
        {
            db.Execute("INSERT INTO characters (firstname,lastname,sim,money,SelectedQuest,biz) VALUES (@name,@last,-1,@cash,'','[]')",
                new DataParameter("name",tag),new DataParameter("last",surname),new DataParameter("cash",cash));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int uid=MakeShopChar("Shop"),other=MakeShopChar("ShopOther"),ownerUuid=MakeShopChar("ShopOwner");
        string name="char_"+uid,otherName="char_"+other;
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uid;db.Insert(account);
        var account2=NewAccount(otherLogin,otherLogin+"@example.invalid");account2.Character1=other;db.Insert(account2);
        int profitBank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=200});
        db.Characters.Where(c=>c.Uuid==ownerUuid).Set(c=>c.Bank,profitBank).Update();
        int shopBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder=owner,Balance=0});
        int shopId=Random.Shared.Next(2000000,20000000);
        const string productName="Сим-карта";
        const string products="[{\"Price\":200,\"Lefts\":1,\"Autosell\":1,\"Name\":\"Сим-карта\",\"Ordered\":false},{\"Price\":80,\"Lefts\":3,\"Autosell\":1,\"Name\":\"Other\",\"Ordered\":true}]";
        db.Insert(new Businesses{Id=shopId,Owner=owner,Type=0,Sellprice=10000,Products=products,Enterpoint="{}",Unloadpoint="{}",Money=shopBank,Mafia=-1,Orders="[]",Tax=0.013});
        int sim=Random.Shared.Next(200000000,850000000);
        int ShopCash(int id)=>db.Characters.Single(c=>c.Uuid==id).Money.Value;
        int Profit()=>db.Money.Single(m=>m.Id==profitBank).Balance;
        string Stock()=>db.Businesses.Single(b=>b.Id==shopId).Products;
        int ShopItems()=>db.ItemsData.Count(i=>i.DataId==name&&i.ItemId==271);
        string fault=tag+"_sim_shop_fault";
        SimShopResult Buy(string expectedOwner=null,int cash=1000,int stock=1,int price=200,int bankBalance=200,int slot=0,int number=0,string snapshot=null,int bankId=-1)=>
            SimShopStore.Buy(db,login,uid,cash,shopId,expectedOwner??owner,shopBank,snapshot??products,0,price,stock,bankId<0?profitBank:bankId,bankBalance,slot,number==0?sim:number,now);
        try
        {
            Check(Buy(expectedOwner:owner+"X")==null&&ShopCash(uid)==1000&&Profit()==200,"shop owner mismatch cannot charge or grant");
            Check(Buy(price:201)==null&&Buy(stock:2)==null&&Buy(cash:999)==null&&Buy(bankBalance:199)==null&&ShopItems()==0,"stale price stock buyer and bank balance all fail closed");
            Check(Buy(cash:100)==null&&Buy(slot:100)==null&&Buy(bankId:shopBank)==null,"insufficient funds slot bounds and wrong profit bank rejected");
            var occupied=new ItemsData{DataId=name,Location="inventory",SlotId=0,ItemId=3,ItemCount=1,ItemData=""};occupied.AutoId=db.InsertWithInt32Identity(occupied);
            Check(Buy()==null&&ShopCash(uid)==1000&&Stock()==products,"occupied inventory slot leaves stock and cash unchanged");
            db.ItemsData.Where(i=>i.AutoId==occupied.AutoId).Delete();
            var alias=new ItemsData{DataId=otherName,Location="inventory",SlotId=1,ItemId=271,ItemCount=1,ItemData="0"+sim};alias.AutoId=db.InsertWithInt32Identity(alias);
            Check(Buy()==null&&ShopItems()==0&&Profit()==200,"legacy numeric SIM alias rejected without collecting revenue");
            db.ItemsData.Where(i=>i.AutoId==alias.AutoId).Delete();
            string round=Guid.NewGuid().ToString("N");db.Insert(new CaseRewardRow{RoundId=round,Index=0,Uuid=other,Sim=sim,Payload="{}",Created=now});
            Check(Buy()==null&&ShopItems()==0&&Stock()==products,"pending case SIM reservation blocks shop purchase");
            db.GetTable<CaseRewardRow>().Where(r=>r.RoundId==round).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={uid} AND NEW.money != OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced buyer debit failure'; END IF; END");
            try
            {
                bool shopFailed=false;try{Buy();}catch(Exception){shopFailed=true;}
                Check(shopFailed&&ShopCash(uid)==1000&&Profit()==200&&Stock()==products&&ShopItems()==0&&db.Businesshistory.Count(h=>h.Bizid==shopId)==0,"late buyer debit failure rolls inventory profit stock and history back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(new[]{(login,uid,sim),(otherLogin,other,sim+1)}.Select(b=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return SimShopStore.Buy(conn,b.Item1,b.Item2,1000,shopId,owner,shopBank,products,0,200,1,profitBank,200,0,b.Item3,now);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(race.Count(x=>x!=null)==1&&ShopCash(uid)+ShopCash(other)==1800&&Profit()==400&&db.ItemsData.Count(i=>(i.DataId==name||i.DataId==otherName)&&i.ItemId==271)==1,"two buyers competing for last SIM stock settle exactly one transaction");
            var won=race.First(x=>x!=null);
            Check(won.Created&&won.Item.AutoId>0&&won.Item.SlotId==0&&won.Cash==800&&won.Bank==400&&won.Stock==0&&won.Products==Stock()&&
                db.Businesshistory.Count(h=>h.Bizid==shopId&&h.Item==productName&&h.Price==200)==1,"winning sale publishes exact durable item and one history row");
            Check(System.Text.Json.JsonDocument.Parse(Stock()).RootElement[1].GetProperty("Ordered").GetBoolean()&&
                System.Text.Json.JsonDocument.Parse(Stock()).RootElement[1].GetProperty("Lefts").GetInt32()==3,"unrelated product fields remain unchanged");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,"Государство").Set(b=>b.Products,products).Update();
            int balance=ShopCash(uid);
            var government=Buy(expectedOwner:"Государство",cash:balance,bankBalance:0,bankId:0,slot:2,number:sim+3);
            Check(government!=null&&ShopCash(uid)==balance-200&&Profit()==400&&government.Bank==0&&government.Stock==0,"government shop debits buyer and stock without redirecting revenue");
            Check(Buy(expectedOwner:"Государство",cash:balance-200,bankBalance:0,bankId:0,slot:3,number:sim+4)==null,"stale stock snapshot cannot replay government sale");
            db.ItemsData.Where(i=>(i.DataId==name||i.DataId==otherName)&&i.ItemId==271).Delete();
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,products).Update();
            db.Characters.Where(c=>c.Uuid==uid).Set(c=>c.Money,1000).Update();
            var nextSim=sim+40;
            SimShopResult Activate(Func<ServerBD,int,int,int,int,bool> capture=null)=>
                SimShopStore.Buy(db,login,uid,1000,shopId,"Государство",shopBank,products,0,200,1,0,0,-1,nextSim,now,capture,true);
            int Installed(int id)=>db.Characters.Single(c=>c.Uuid==id).Sim.GetValueOrDefault(-1);
            var inactive=new ItemsData{DataId=WarehouseStore.LocationName(uid),Location="warehouse",SlotId=0,ItemId=271,ItemCount=1,ItemData=(sim+41).ToString()};
            inactive.AutoId=db.InsertWithInt32Identity(inactive);
            Check(Activate()==null&&Installed(uid)==-1&&ShopCash(uid)==1000&&Stock()==products,"existing inactive parcel SIM blocks a new purchase");
            db.ItemsData.Where(x=>x.AutoId==inactive.AutoId).Delete();
            var simLegacyBag=new ItemsData{DataId=name,Location="accessories",SlotId=8,ItemId=-5,ItemCount=1,ItemData="40_0_true"};
            simLegacyBag.AutoId=db.InsertWithInt32Identity(simLegacyBag);
            var bagSim=new ItemsData{DataId="backpack_"+simLegacyBag.AutoId,Location="backpack",SlotId=0,ItemId=271,ItemCount=1,ItemData=(sim+44).ToString()};
            bagSim.AutoId=db.InsertWithInt32Identity(bagSim);
            Check(Activate()==null&&Installed(uid)==-1&&ShopCash(uid)==1000&&Stock()==products,"legacy SIM in owned backpack blocks a new purchase");
            db.ItemsData.Where(x=>x.AutoId==simLegacyBag.AutoId||x.AutoId==bagSim.AutoId).Delete();
            bool activationFailed=false;try{Activate((d,a,b,c,e)=>false);}catch(Exception){activationFailed=true;}
            Check(activationFailed&&Installed(uid)==-1&&ShopCash(uid)==1000&&Stock()==products&&ShopItems()==0,"failed settlement rolls activation back with wallet and stock");
            var firstActivation=Activate();
            Check(firstActivation!=null&&firstActivation.ActivatedSim==nextSim&&firstActivation.Item==null&&Installed(uid)==nextSim&&ShopCash(uid)==800&&ShopItems()==0,"ordinary first purchase directly activates with no physical SIM");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,products).Update();
            db.Characters.Where(c=>c.Uuid==uid).Set(c=>c.Money,1000).Update();
            Check(Activate()==null&&Installed(uid)==nextSim&&ShopCash(uid)==1000&&Stock()==products,"active SIM prevents second purchase without charge");
            const int premiumPrice=5000;
            db.Accounts.Where(a=>a.Login==otherLogin).Set(a=>a.Redbucks,premiumPrice*2).Update();
            int premiumCash=ShopCash(other);
            var premium=PurchaseStore.BuyItem(db,otherLogin,other,premiumCash,premiumPrice*2,null,null,0,premiumPrice,false,271,1,1,(sim+42).ToString(),Array.Empty<int>(),true);
            Check(premium.Applied&&premium.ActivatedSim==sim+42&&premium.Items.Count==0&&Installed(other)==sim+42&&premium.Rb==premiumPrice,"premium first purchase activates directly and charges existing price once");
            var secondPremium=PurchaseStore.BuyItem(db,otherLogin,other,premiumCash,premiumPrice,null,null,0,premiumPrice,false,271,1,1,(sim+43).ToString(),Array.Empty<int>(),true);
            Check(!secondPremium.Applied&&Installed(other)==sim+42&&db.Accounts.Single(a=>a.Login==otherLogin).Redbucks==premiumPrice,"premium second purchase cannot debit or replace active SIM");
            // Paid replacement uses one existing SIM and permanently retires
            // the prior number; old message rows are never deleted.
            int[] tiers={10000,7500,5000,3000,2000,1000,500};
            for(int length=1;length<=7;length++)
            {
                int sample=int.Parse(new string('8',length));
                Check(SimNumberChangeStore.TryPrice(sample,out int tier)&&tier==tiers[length-1],"approved server number length tier");
            }
            Check(!SimNumberChangeStore.TryPrice(10000000,out _)&&!SimNumberChangeStore.TryPrice(0,out _),"paid change accepts only one to seven digits");
            int desired=-1;
            for(int attempt=0;attempt<100;attempt++)
            {
                int candidate=Random.Shared.Next(1_000_000,9_999_999);
                if(SimNumberChangeStore.Available(db,uid,nextSim,candidate)){desired=candidate;break;}
            }
            Check(desired>0,"disposable available desired phone number");
            db.Accounts.Where(a=>a.Login==login).Set(a=>a.Redbucks,1000).Update();
            Check(!SimNumberChangeStore.Change(db,otherLogin,uid,nextSim,desired,1000,500,now)&&
                !SimNumberChangeStore.Change(db,login,uid,nextSim,desired,1000,499,now)&&Installed(uid)==nextSim,"foreign account and forged price reject without debit");
            string simChangeFault=tag+"_sim_change_fault";
            db.Execute($"CREATE TRIGGER {simChangeFault} BEFORE UPDATE ON accounts FOR EACH ROW BEGIN IF OLD.redbucks != NEW.redbucks AND NEW.login='{login}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced SIM debit'; END IF; END");
            try
            {
                bool simDebitFailed=false;try{SimNumberChangeStore.Change(db,login,uid,nextSim,desired,1000,500,now);}catch(Exception){simDebitFailed=true;}
                Check(simDebitFailed&&Installed(uid)==nextSim&&!PurchaseStore.IsRetiredSim(db,nextSim)&&db.Accounts.Single(a=>a.Login==login).Redbucks==1000,"late RB failure rolls retirement and SIM assignment back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {simChangeFault}");}
            Check(SimNumberChangeStore.Change(db,login,uid,nextSim,desired,1000,500,now)&&Installed(uid)==desired&&
                PurchaseStore.IsRetiredSim(db,nextSim)&&db.Accounts.Single(a=>a.Login==login).Redbucks==500&&ShopItems()==0,"paid change updates one SIM, exact RB debit and durable retirement");
            Check(!SimNumberChangeStore.Change(db,login,uid,nextSim,desired,500,500,now),"stale old number cannot replay confirmation");
            using(var retiredLock=db.BeginTransaction())
            {
                Check(!PurchaseStore.LockIdentifier(db,271,nextSim.ToString()),"retired number cannot be bought, awarded or imported again");
                retiredLock.Commit();
            }
            db.Execute("DELETE FROM retired_sim_numbers WHERE number=@n AND former_uuid=@u",new DataParameter("n",nextSim),new DataParameter("u",uid));
            // Exercise the ticket shop on an isolated round within the disposable database.
            uint oldRound=db.Lottery.Single().Number;
            uint shopRound=(uint)Random.Shared.Next(200000000,850000000);
            const string lotteryProducts="[ {\"Price\":500,\"Lefts\":1,\"Autosell\":0,\"Name\":\"Лотерейный билет\",\"Ordered\":false} ]";
            db.Lottery.Set(r=>r.Number,shopRound).Update();
            db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other).Set(c=>c.Money,1000).Update();
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,owner).Set(b=>b.Products,lotteryProducts).Update();
            int History()=>db.Businesshistory.Count(h=>h.Bizid==shopId&&h.Item=="Лотерейный билет");
            int Tickets()=>db.LotteryPlayers.Count(t=>t.Number==shopRound);
            LotteryShopResult TicketBuy(uint requested=0,int cash=1000,int stock=1,int bankBalance=400,string snapshot=null,string expectedOwner=null,int bankId=-1)=>
                LotteryShopStore.Buy(db,login,uid,cash,shopId,expectedOwner??owner,shopBank,snapshot??lotteryProducts,0,stock,bankId<0?profitBank:bankId,bankBalance,requested==0?shopRound:requested,now);
            try
            {
                Check(TicketBuy(requested:shopRound+1)==null&&Tickets()==0&&ShopCash(uid)==1000&&Profit()==400,"stale lottery round cannot consume shop stock or cash");
                Check(TicketBuy(stock:2)==null&&TicketBuy(bankBalance:399)==null&&TicketBuy(cash:999)==null&&TicketBuy(expectedOwner:owner+"X")==null&&Tickets()==0&&Stock()==lotteryProducts,"stale shop stock bank buyer and owner block ticket sale");
                Check(TicketBuy(snapshot:lotteryProducts.Replace("500","501"))==null&&Tickets()==0,"ticket price is fixed by server");
                db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON businesshistory FOR EACH ROW BEGIN IF NEW.bizid={shopId} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced lottery history failure'; END IF; END");
                try
                {
                    bool ticketFailed=false;try{TicketBuy();}catch(Exception){ticketFailed=true;}
                    Check(ticketFailed&&Tickets()==0&&ShopCash(uid)==1000&&Profit()==400&&Stock()==lotteryProducts&&History()==0,"late ticket history failure rolls ticket stock and bank credit back");
                }
                finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
                db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={uid} AND NEW.money != OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced lottery debit failure'; END IF; END");
                try
                {
                    bool ticketFailed=false;try{TicketBuy();}catch(Exception){ticketFailed=true;}
                    Check(ticketFailed&&Tickets()==0&&ShopCash(uid)==1000&&Profit()==400&&Stock()==lotteryProducts&&History()==0,"late debit rolls back ticket history stock and bank credit");
                }
                finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
                var lotteryRace=await Task.WhenAll(new[]{(login,uid),(otherLogin,other)}.Select(b=>Task.Run(()=>{
                    using var conn=new ServerBD("MainDB");
                    try{return LotteryShopStore.Buy(conn,b.Item1,b.Item2,1000,shopId,owner,shopBank,lotteryProducts,0,1,profitBank,400,shopRound,now);}
                    catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
                })));
                Check(lotteryRace.Count(x=>x!=null)==1&&Tickets()==1&&ShopCash(uid)+ShopCash(other)==1500&&Profit()==900&&History()==1,"last lottery stock concurrent buyers deliver exactly one ticket and credit");
                var lotteryWon=lotteryRace.First(x=>x!=null);
                Check(lotteryWon.Ticket.Ticket==1&&lotteryWon.Ticket.TicketCount==1&&lotteryWon.Cash==500&&lotteryWon.Bank==900&&lotteryWon.Products==Stock()&&lotteryWon.Stock==0,"ticket number count and shop snapshot persisted");
                Check(TicketBuy(bankBalance:900)==null&&Tickets()==1&&History()==1,"stale stock cannot replay ticket sale");
                db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,"Государство").Set(b=>b.Products,lotteryProducts).Update();
                int before=ShopCash(uid);
                var govtTicket=TicketBuy(cash:before,bankBalance:0,expectedOwner:"Государство",bankId:0);
                Check(govtTicket!=null&&govtTicket.Ticket.Ticket==2&&Tickets()==2&&ShopCash(uid)==before-500&&Profit()==900&&History()==2,"government ticket sale has no owner credit");
                db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,lotteryProducts).Update();
                db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Money,1000).Update();
                var buyTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");
                    try{return LotteryShopStore.Buy(conn,otherLogin,other,1000,shopId,"Государство",shopBank,lotteryProducts,0,1,0,0,shopRound,now);}
                    catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}});
                var drawTask=Task.Run(()=>{using var conn=new ServerBD("MainDB");return LotteryStore.Draw(conn,shopRound);});
                await Task.WhenAll(buyTask,drawTask);
                var finalTicket=buyTask.Result;var drawResult=drawTask.Result;
                Check(drawResult!=null&&drawResult.TicketCount==(finalTicket==null?2:3)&&
                    ShopCash(other)==(finalTicket==null?1000:500)&&History()==(finalTicket==null?2:3)&&
                    drawResult.Payout.Amount==drawResult.TicketCount*LotteryStore.JackpotPerTicket,
                    "draw and shop sale share round mutex: accepted tickets included before draw, closed-round sale rejected");
            }
            finally
            {
                db.Execute($"DROP TRIGGER IF EXISTS {fault}");
                db.LotteryPlayers.Where(t=>t.Number==shopRound).Delete();
                db.GetTable<PayoutRow>().Where(r=>r.Source=="lottery:"+shopRound).Delete();
                db.Lottery.Set(r=>r.Number,oldRound).Update();
            }
            const string itemProducts="[ {\"Price\":60,\"Lefts\":2,\"Autosell\":1,\"Name\":\"Чипсы\",\"Ordered\":false} ]";
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,owner).Set(b=>b.Type,0).Set(b=>b.Products,itemProducts).Update();
            db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other).Set(c=>c.Money,1000).Update();
            int baseProfit=Profit();
            int ItemHistory()=>db.Businesshistory.Count(h=>h.Bizid==shopId&&h.Item=="Чипсы");
            ItemShopResult BuyItem(string expectedProducts=null,int stock=2,int cash=1000,int bankBalance=-1,int item=3,int cap=5,string data="",int slot=10,ItemsData before=null)=>
                ItemShopStore.Buy(db,login,uid,cash,shopId,0,owner,shopBank,expectedProducts??itemProducts,0,"Чипсы",60,stock,
                    profitBank,bankBalance<0?baseProfit:bankBalance,item,cap,data,slot,before,now);
            Check(BuyItem(item:271)==null&&BuyItem(item:272)==null&&BuyItem(item:0)==null&&BuyItem(item:19)==null&&
                BuyItem(slot:100)==null&&BuyItem(data:new string('x',47))==null&&ItemHistory()==0&&Profit()==baseProfit,
                "ordinary item shop rejects unique identifier mints, invalid item and location");
            var firstItem=BuyItem();
            Check(firstItem!=null&&firstItem.Item.ItemId==3&&firstItem.Item.AutoId>0&&firstItem.Item.SlotId==10&&firstItem.Item.ItemCount==1&&
                firstItem.Created&&ShopCash(uid)==940&&Profit()==baseProfit+60&&Stock()==firstItem.Products&&ItemHistory()==1,
                "ordinary shop commits exact new item cash stock bank and history together");
            string nextProducts=Stock();int itemCash=ShopCash(uid),itemProfit=Profit();
            var beforeItem=firstItem.Item;
            var wrongCount=new ItemsData{AutoId=beforeItem.AutoId,DataId=name,Location="inventory",SlotId=10,ItemId=3,ItemCount=2,ItemData=""};
            var wrongData=new ItemsData{AutoId=beforeItem.AutoId,DataId=name,Location="inventory",SlotId=10,ItemId=3,ItemCount=1,ItemData="other"};
            Check(BuyItem(nextProducts,1,itemCash,itemProfit,before:wrongCount)==null&&
                BuyItem(nextProducts,1,itemCash,itemProfit,before:wrongData)==null&&BuyItem(nextProducts,1,itemCash,itemProfit,cap:1,before:beforeItem)==null&&
                BuyItem(nextProducts,1,itemCash,itemProfit)==null&&ItemHistory()==1&&ShopCash(uid)==940,
                "occupied slot, full stack, stale count and mismatched metadata deny charge");
            var duplicateItem=new ItemsData{DataId=name,Location="inventory",SlotId=10,ItemId=3,ItemCount=1,ItemData=""};
            duplicateItem.AutoId=db.InsertWithInt32Identity(duplicateItem);
            Check(BuyItem(nextProducts,1,itemCash,itemProfit,before:beforeItem)==null&&ItemHistory()==1&&Stock()==nextProducts,"duplicate persisted slot blocks purchase");
            db.ItemsData.Where(i=>i.AutoId==duplicateItem.AutoId).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={uid} AND NEW.money != OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced ordinary shop debit failure'; END IF; END");
            try
            {
                bool itemFailed=false;try{BuyItem(nextProducts,1,itemCash,itemProfit,before:beforeItem);}catch(Exception){itemFailed=true;}
                Check(itemFailed&&db.ItemsData.Single(i=>i.AutoId==beforeItem.AutoId).ItemCount==1&&ShopCash(uid)==940&&
                    Profit()==itemProfit&&Stock()==nextProducts&&ItemHistory()==1,"late ordinary shop debit rolls increment stock and bank/history back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var secondItem=BuyItem(nextProducts,1,itemCash,itemProfit,before:beforeItem);
            Check(secondItem!=null&&!secondItem.Created&&secondItem.Item.AutoId==beforeItem.AutoId&&secondItem.Item.ItemCount==2&&
                db.ItemsData.Count(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==10)==1&&ShopCash(uid)==880&&Profit()==baseProfit+120&&ItemHistory()==2,
                "stackable purchase increments one exact existing SQL identity");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,itemProducts).Update();
            var itemRace=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return ItemShopStore.Buy(conn,login,uid,880,shopId,0,owner,shopBank,itemProducts,0,"Чипсы",60,2,profitBank,baseProfit+120,3,5,"",11,null,now);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(itemRace.Count(x=>x!=null)==1&&ShopCash(uid)==820&&Profit()==baseProfit+180&&ItemHistory()==3&&
                db.ItemsData.Count(i=>i.DataId==name&&i.Location=="inventory"&&i.SlotId==11)==1,"concurrent identical buyer and slot commits once");
            string lastStock=itemProducts.Replace("Lefts\":2","Lefts\":1");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,lastStock).Update();
            var lastRace=await Task.WhenAll(new[]{(login,uid,820),(otherLogin,other,ShopCash(other))}.Select(buyer=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return ItemShopStore.Buy(conn,buyer.Item1,buyer.Item2,buyer.Item3,shopId,0,owner,shopBank,lastStock,0,"Чипсы",60,1,profitBank,baseProfit+180,3,5,"",12,null,now);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(lastRace.Count(x=>x!=null)==1&&Profit()==baseProfit+240&&ItemHistory()==4&&
                db.ItemsData.Count(i=>(i.DataId==name||i.DataId==otherName)&&i.Location=="inventory"&&i.SlotId==12)==1,"last ordinary stock sold exactly once");
            const string bagProducts="[ {\"Price\":100,\"Lefts\":1,\"Autosell\":1,\"Name\":\"Сумка\",\"Ordered\":false} ]";
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,"Государство").Set(b=>b.Products,bagProducts).Update();
            int bagCash=ShopCash(uid);
            var bag=ItemShopStore.Buy(db,login,uid,bagCash,shopId,0,"Государство",shopBank,bagProducts,0,"Сумка",100,1,0,0,-5,1,"40_0_true",13,null,now);
            Check(bag!=null&&bag.Item.ItemId==-5&&bag.Item.ItemData=="40_0_true"&&bag.Item.ItemCount==1&&ShopCash(uid)==bagCash-100&&Profit()==baseProfit+240,
                "government backpack sale preserves signed item id and exact metadata without profit credit");
            const string burgerProducts="[ {\"Price\":50,\"Lefts\":1,\"Autosell\":1,\"Name\":\"Бургер\",\"Ordered\":false} ]";
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Type,8).Set(b=>b.Products,burgerProducts).Update();
            int burgerCash=ShopCash(uid);
            var burger=ItemShopStore.Buy(db,login,uid,burgerCash,shopId,8,"Государство",shopBank,burgerProducts,0,"Бургер",50,1,0,0,6,5,"",14,null,now);
            Check(burger!=null&&burger.Item.ItemId==6&&ShopCash(uid)==burgerCash-50&&burger.Stock==0,"type 8 food shop commits an ordinary item and stock");
            const string toolProducts="[ {\"Price\":100,\"Lefts\":1,\"Autosell\":1,\"Name\":\"Усиленная кирка\",\"Ordered\":false} ]";
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Type,0).Set(b=>b.Products,toolProducts).Update();
            int toolCash=ShopCash(uid);
            var tool=ItemShopStore.Buy(db,login,uid,toolCash,shopId,0,"Государство",shopBank,toolProducts,0,"Усиленная кирка",100,1,0,0,235,1,"1248",15,null,now);
            Check(tool!=null&&tool.Created&&tool.Item.ItemData=="1248"&&db.ItemsData.Single(i=>i.AutoId==tool.Item.AutoId).ItemData=="1248"&&
                ShopCash(uid)==toolCash-100,"tool durability metadata remains exact in persisted purchased item");
            // Bulk job fuel purchase must use the exact gas-station stock and
            // cash/profit/history transaction, not the old separate takeProd call.
            const string fuelProducts="[{\"Price\":5,\"Lefts\":80,\"Autosell\":1,\"Name\":\"Бензин\",\"Ordered\":false},{\"Price\":8,\"Lefts\":7,\"Name\":\"Other\"}]";
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,owner).Set(b=>b.Type,1).Set(b=>b.Products,fuelProducts).Update();
            db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other).Set(c=>c.Money,1000).Update();
            int fuelProfit=Profit(),fuelHistory=db.Businesshistory.Count(h=>h.Bizid==shopId);
            bool FuelUnchanged()=>ShopCash(uid)==1000&&Profit()==fuelProfit&&Stock()==fuelProducts&&db.Businesshistory.Count(h=>h.Bizid==shopId)==fuelHistory;
            FuelDepotResult Fill(int liters=20,int loaded=900,int unit=5,int stock=80,string snapshot=null,int cash=1000,string currentOwner=null,int bank=-1)=>
                FuelDepotStore.Buy(db,login,uid,cash,shopId,currentOwner??owner,shopBank,snapshot??fuelProducts,unit,stock,bank<0?profitBank:bank,fuelProfit,loaded,liters,now);
            Check(FuelDepotStore.TryQuote(900,100,5,out var total)&&total==500,"mechanic fuel exact remaining capacity and total");
            Check(!FuelDepotStore.TryQuote(900,101,5,out _)&&!FuelDepotStore.TryQuote(0,int.MaxValue,5,out _)&&!FuelDepotStore.TryQuote(0,1000,int.MaxValue,out _)&&
                !FuelDepotStore.TryQuote(-1,1,1,out _)&&!FuelDepotStore.TryQuote(0,0,1,out _)&&!FuelDepotStore.TryQuote(0,1,0,out _),"mechanic fuel rejects overflow and invalid capacity");
            Check(Fill(liters:81)==null&&Fill(loaded:990)==null&&Fill(unit:6)==null&&Fill(stock:79)==null&&Fill(cash:999)==null&&Fill(currentOwner:owner+"X")==null&&Fill(bank:shopBank)==null&&FuelUnchanged(),"bulk fuel stale quote or insufficient stock cannot change cash, business, bank or history");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Type,0).Update();
            Check(Fill()==null&&FuelUnchanged(),"bulk fuel cannot buy at a non-gas business");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Type,1).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={uid} AND NEW.money != OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced fuel debit failure'; END IF; END");
            try{bool fuelFail=false;try{Fill();}catch(Exception){fuelFail=true;}Check(fuelFail&&FuelUnchanged(),"fuel debit failure rolls back every stock, profit and history mutation");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var fuelSale=Fill();
            Check(fuelSale!=null&&fuelSale.LoadedFuel==920&&fuelSale.Quantity==20&&fuelSale.Price==100&&fuelSale.Stock==60&&ShopCash(uid)==900&&Profit()==fuelProfit+100&&
                db.Businesshistory.Count(h=>h.Bizid==shopId&&h.Item=="Бензин"&&h.Price==100)==1&&Stock().Contains("\"Lefts\":60")&&Stock().Contains("\"Lefts\":7"),"bulk fuel purchase commits exact quantity, total cash, owner profit and unrelated product stock");
            Check(Fill()==null,"stale bulk fuel quote cannot repeat");
            string fuelLast=fuelProducts.Replace("Lefts\":80","Lefts\":10");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Products,fuelLast).Update();
            var fuelRace=await Task.WhenAll(new[]{(login,uid,900),(otherLogin,other,1000)}.Select(buy=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");try{return FuelDepotStore.Buy(conn,buy.Item1,buy.Item2,buy.Item3,shopId,owner,shopBank,fuelLast,5,10,profitBank,fuelProfit+100,500,10,now);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(fuelRace.Count(x=>x!=null)==1&&Profit()==fuelProfit+150&&ShopCash(uid)+ShopCash(other)==1850&&Stock().Contains("\"Lefts\":0"),"two mechanics competing for final depot stock settle once");
            db.Businesses.Where(b=>b.Id==shopId).Set(b=>b.Owner,"Государство").Set(b=>b.Products,fuelProducts).Update();
            int govCash=ShopCash(uid);var govFuel=FuelDepotStore.Buy(db,login,uid,govCash,shopId,"Государство",shopBank,fuelProducts,5,80,0,0,0,10,now);
            Check(govFuel!=null&&govFuel.LoadedFuel==10&&ShopCash(uid)==govCash-50&&Profit()==fuelProfit+150&&govFuel.Stock==70,"government fuel depot credits no private profit");



        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Businesshistory.Where(h=>h.Bizid==shopId).Delete();db.Businesses.Where(b=>b.Id==shopId).Delete();
            db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==other).Delete();db.ItemsData.Where(i=>i.DataId==name||i.DataId==otherName).Delete();
            db.Money.Where(m=>m.Id==profitBank||m.Id==shopBank).Delete();db.Accounts.Where(a=>a.Login==login||a.Login==otherLogin).Delete();
            db.Characters.Where(c=>c.Uuid==uid||c.Uuid==other||c.Uuid==ownerUuid).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string buyerLogin=tag+"_MechanicBuyer",sellerLogin=tag+"_MechanicSeller",buyerName=tag+"_MechanicBuyer",sellerName=tag+"_MechanicSeller";
        int MakeActor(string last,int cash)
        {
            db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,@last,@cash,'','[]',0)",new DataParameter("first",tag),new DataParameter("last",last),new DataParameter("cash",cash));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int mechBuyer=MakeActor("MechanicBuyer",5000),mechSeller=MakeActor("MechanicSeller",100);
        var mechAccountA=NewAccount(buyerLogin,buyerLogin+"@example.invalid");mechAccountA.Character1=mechBuyer;db.Insert(mechAccountA);
        var mechAccountB=NewAccount(sellerLogin,sellerLogin+"@example.invalid");mechAccountB.Character1=mechSeller;db.Insert(mechAccountB);
        const string plate="MCHTEST1",otherPlate="MCHTEST2";
        int car=db.InsertWithInt32Identity(new Vehicles{Holder=buyerName,Number=plate,Model="adder",Health=400,Fuel=30,Components="{}",Tag="",Keynum=4});
        int other=db.InsertWithInt32Identity(new Vehicles{Holder=buyerName,Number=otherPlate,Model="neon",Health=200,Fuel=20,Components="{}",Tag="",Keynum=3});
        var q=new MechanicServiceSnapshot{Kind=MechanicServiceKind.Repair,Target=MechanicTargetKind.Personal,Buyer=mechBuyer,Seller=mechSeller,BuyerLogin=buyerLogin,SellerLogin=sellerLogin,BuyerName=buyerName,SellerName=sellerName,
            VehicleId=car,Plate=plate,Model="adder",Owner=buyerName,KeyNum=4,Price=1200};
        Guid operation=Guid.NewGuid();string receipt=operation.ToString("N"),fault=tag+"_mechanic_fail";
        int mechOrg=db.InsertWithInt32Identity(new Organizations{OwnerUUID=mechBuyer,Name=tag[..12]+"_MechOrg",Ranks="{}",Departments="{}",Status=1});
        int otherMechOrg=db.InsertWithInt32Identity(new Organizations{OwnerUUID=mechSeller,Name=tag[..12]+"_OtherMechOrg",Ranks="{}",Departments="{}",Status=1});
        const string orgPlate="MCHORG1",orgOtherPlate="MCHORG2";
        db.Insert(new Orgvehicles{Organization=mechOrg,Number=orgPlate,Model="adder",Position=0,Rank=2,Components="{}",Petrol=20});
        db.Insert(new Orgvehicles{Organization=otherMechOrg,Number=orgOtherPlate,Model="neon",Position=0,Rank=0,Components="{}",Petrol=55});
        bool CaptureMechanic(ServerBD conn,MechanicServiceReceipt item)=>FinanceLedgerStore.AppendMechanic(conn,item.Buyer,item.Seller,item.Operation,item.Price,item.Kind==(int)MechanicServiceKind.Fuel);
        (long,long) MechanicTotals(int id)=>FinanceLedgerStore.ReadCaptured(db,id,DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(1));
        bool Unchanged()=>db.Characters.Single(c=>c.Uuid==mechBuyer).Money==5000&&db.Characters.Single(c=>c.Uuid==mechSeller).Money==100&&db.Vehicles.Single(v=>v.AutoId==car).Health==400&&
            db.Vehicles.Single(v=>v.AutoId==other).Health==200&&!db.GetTable<MechanicServiceReceipt>().Any(r=>r.Operation==receipt);
        MechanicServiceReceipt Sell()=>MechanicServiceStore.Settle(db,q,operation,5000,100,CaptureMechanic);
        try
        {
            Check(MechanicServiceStore.TryPrice(MechanicServiceKind.Repair,1200,0,0,0,0,0,out int repair)&&repair==1200,"mechanic repair price bound valid");
            Check(!MechanicServiceStore.TryPrice(MechanicServiceKind.Repair,999,0,0,0,0,0,out _)&&!MechanicServiceStore.TryPrice(MechanicServiceKind.Repair,1501,0,0,0,0,0,out _),"mechanic repair price rejects out of range");
            Check(MechanicServiceStore.TryPrice(MechanicServiceKind.Fuel,0,10,5,20,30,40,out int fuelPrice)&&fuelPrice==50,"mechanic agreed fuel price and exact tank capacity");
            Check(!MechanicServiceStore.TryPrice(MechanicServiceKind.Fuel,0,11,5,20,30,40,out _)&&!MechanicServiceStore.TryPrice(MechanicServiceKind.Fuel,0,int.MaxValue,10,20,30,40,out _)&&
                !MechanicServiceStore.TryPrice(MechanicServiceKind.Fuel,0,10,5,9,30,40,out _)&&!MechanicServiceStore.TryPrice(MechanicServiceKind.Fuel,0,0,1,20,30,40,out _),"mechanic fuel rejects clamping, overflow, empty and unavailable cargo");
            var intents=new MechanicServiceIntentStore();var ba=new object();var bc=new object();var bs=new object();var sa=new object();var sc=new object();var ss=new object();var work=new object();var target=new object();var asset=new object();
            var intent=intents.Issue(q,ba,bc,bs,sa,sc,ss,work,target,asset,5,now);
            Check(intent!=null&&intents.Take(mechBuyer,intent.Token,ba,bc,new object(),now)==null&&intents.Take(mechBuyer,Guid.NewGuid(),ba,bc,bs,now)==null,"mechanic foreign token or session cannot consume quote");
            Check(intent.Matches(q,ba,bc,bs,sa,sc,ss,work,target,asset,5,now)&&!intent.Matches(q,ba,bc,bs,sa,sc,ss,work,new object(),asset,5,now)&&
                !intent.Matches(q,ba,bc,bs,sa,sc,ss,work,target,asset,6,now),"mechanic quote binds exact target and ownership epoch");
            Check(intents.Issue(q,ba,bc,bs,sa,sc,ss,work,target,asset,5,now)==null&&intents.Take(mechBuyer,intent.Token,ba,bc,bs,now)==intent&&intents.Take(mechBuyer,intent.Token,ba,bc,bs,now)==null,"mechanic one live quote and one-time confirmation");
            intent=intents.Issue(q,ba,bc,bs,sa,sc,ss,work,target,asset,5,now);Check(intents.Take(mechBuyer,intent.Token,ba,bc,bs,now.AddMinutes(2))==null,"mechanic quote expires");
            q.Owner="NotOwner";Check(Sell()==null&&Unchanged(),"mechanic stale owner cannot charge or repair");q.Owner=buyerName;
            q.Plate=otherPlate;Check(Sell()==null&&Unchanged(),"mechanic stale plate cannot repair different car");q.Plate=plate;
            q.SellerLogin=buyerLogin;Check(Sell()==null&&Unchanged(),"mechanic same account cannot transfer");q.SellerLogin=sellerLogin;
            Check(MechanicServiceStore.Settle(db,q,operation,4999,100,CaptureMechanic)==null&&Unchanged(),"mechanic stale wallet cannot repair");
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON mechanic_service_receipts FOR EACH ROW BEGIN IF NEW.operation='{receipt}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced mechanic receipt failure'; END IF; END");
            try{bool mechanicFailed=false;try{Sell();}catch(Exception){mechanicFailed=true;}Check(mechanicFailed&&Unchanged(),"mechanic receipt failure rolls back cash and personal repair");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>{using var conn=new ServerBD("MainDB");try{return MechanicServiceStore.Settle(conn,q,operation,5000,100,CaptureMechanic);}catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}})));
            var paid=race.Single(x=>x!=null);
            Check(paid.Price==1200&&db.Characters.Single(c=>c.Uuid==mechBuyer).Money==3800&&db.Characters.Single(c=>c.Uuid==mechSeller).Money==1300&&db.Vehicles.Single(v=>v.AutoId==car).Health==1000&&db.Vehicles.Single(v=>v.AutoId==other).Health==200&&!paid.Published,"mechanic atomic personal repair, cash and one receipt pending native publication");
            Check(MechanicServiceStore.Settle(db,q,operation,3800,1300,CaptureMechanic)==null&&MechanicServiceStore.MarkPublished(db,paid)&&!MechanicServiceStore.MarkPublished(db,paid),"mechanic durable receipt prevents replay and publishes once");
            Check(MechanicTotals(mechBuyer)==(0L,1200L)&&MechanicTotals(mechSeller)==(1200L,0L),"mechanic repair race and replay record exactly one actual debit and receipt");
            q.Kind=MechanicServiceKind.Fuel;q.Price=50;q.Liters=10;q.UnitPrice=5;q.Cargo=20;q.TargetFuel=30;q.MaxFuel=40;
            Guid fuelToken=Guid.NewGuid();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={mechSeller} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced mechanic earnings failure'; END IF; END");
            try{bool financeMechanicFailed=false;try{MechanicServiceStore.Settle(db,q,fuelToken,3800,1300,CaptureMechanic);}catch(Exception){financeMechanicFailed=true;}
                Check(financeMechanicFailed&&MechanicTotals(mechBuyer)==(0L,1200L)&&MechanicTotals(mechSeller)==(1200L,0L)&&db.Vehicles.Single(v=>v.AutoId==car).Fuel==30&&db.Characters.Single(c=>c.Uuid==mechBuyer).Money==3800&&db.Characters.Single(c=>c.Uuid==mechSeller).Money==1300&&!db.GetTable<MechanicServiceReceipt>().Any(r=>r.Operation==fuelToken.ToString("N")),"mechanic income insertion failure rolls back buyer event, both wallets, fuel and receipt");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var fill=MechanicServiceStore.Settle(db,q,fuelToken,3800,1300,CaptureMechanic);
            Check(fill!=null&&fill.CargoAfter==10&&fill.FuelAfter==40&&db.Vehicles.Single(v=>v.AutoId==car).Fuel==40&&db.Vehicles.Single(v=>v.AutoId==other).Fuel==20&&
                db.Characters.Single(c=>c.Uuid==mechBuyer).Money==3750&&db.Characters.Single(c=>c.Uuid==mechSeller).Money==1350,"mechanic exact personal fuel settlement conserves price, cargo and selected vehicle");
            Check(MechanicTotals(mechBuyer)==(0L,1250L)&&MechanicTotals(mechSeller)==(1250L,0L),"mechanic fuel retry settles exact cost once");
            q.TargetFuel=20;
            Check(MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3750,1350,CaptureMechanic)==null,"unpublished mechanic receipt blocks a distinct new payment");
            Check(MechanicServiceStore.MarkPublished(db,fill),"confirmed fuel publication allows later independent services");
            q.Target=MechanicTargetKind.Native;q.VehicleId=0;q.Owner=null;q.KeyNum=0;
            Check(MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3750,1350,CaptureMechanic)==null,"mechanic persistent plate cannot masquerade as native-only");
            q.Plate="JOB-X";q.Model="taxi";q.TargetFuel=20;q.MaxFuel=50;
            var native=MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3750,1350,CaptureMechanic);
            Check(native!=null&&native.Target==(int)MechanicTargetKind.Native&&!native.Published&&native.FuelAfter==30&&db.Characters.Single(c=>c.Uuid==mechBuyer).Money==3700,"mechanic native-only receipt retained for exact runtime publication");
            Check(MechanicServiceStore.MarkPublished(db,native),"native receipt acknowledgment releases the actors for another quote");
            q.Target=MechanicTargetKind.Organization;q.OrgId=mechOrg;q.OrgSlot=0;q.OrgRank=1;q.Plate=orgPlate;q.Model="adder";
            Check(MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3700,1400,CaptureMechanic)==null&&db.Orgvehicles.Single(v=>v.Organization==mechOrg).Petrol==20,"mechanic stale organization rank cannot charge or fill");
            q.OrgRank=2;
            var orgFill=MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3700,1400,CaptureMechanic);
            Check(orgFill!=null&&orgFill.OrgId==mechOrg&&orgFill.FuelAfter==30&&db.Orgvehicles.Single(v=>v.Organization==mechOrg).Petrol==30&&
                db.Orgvehicles.Single(v=>v.Organization==otherMechOrg).Petrol==55&&db.Characters.Single(c=>c.Uuid==mechBuyer).Money==3650,"mechanic organization fuel persists only exact selected family vehicle");
            Check(MechanicServiceStore.MarkPublished(db,orgFill),"organization fuel publication acknowledged exactly once");
            q.Kind=MechanicServiceKind.Repair;q.Price=1200;q.Liters=0;q.UnitPrice=0;q.Cargo=0;q.TargetFuel=0;q.MaxFuel=0;
            var orgRepair=MechanicServiceStore.Settle(db,q,Guid.NewGuid(),3650,1450,CaptureMechanic);
            Check(orgRepair!=null&&!orgRepair.Published&&db.Orgvehicles.Single(v=>v.Organization==mechOrg).Petrol==30&&db.Characters.Single(c=>c.Uuid==mechSeller).Money==2650,"mechanic organization repair keeps native publication receipt and fuel unchanged");
            Check(MechanicTotals(mechBuyer)==(0L,2550L)&&MechanicTotals(mechSeller)==(2550L,0L),"personal native and organization service payments all captured once");
            Check(db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@actor AND source='mechanic-repair'",new DataParameter("actor",mechSeller))==2&&db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@actor AND source='mechanic-fuel'",new DataParameter("actor",mechSeller))==3,"mechanic repair and fuel earnings separately classified");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Execute("DELETE FROM regal_finance_events WHERE actor=@a OR actor=@b",new DataParameter("a",mechBuyer),new DataParameter("b",mechSeller));db.GetTable<MechanicServiceReceipt>().Where(r=>r.Buyer==mechBuyer).Delete();
            db.Orgvehicles.Where(v=>v.Organization==mechOrg||v.Organization==otherMechOrg).Delete();db.Organizations.Where(o=>o.Organization==mechOrg||o.Organization==otherMechOrg).Delete();
            db.Vehicles.Where(v=>v.AutoId==car||v.AutoId==other).Delete();db.Accounts.Where(mechAccountA=>mechAccountA.Login==buyerLogin||mechAccountA.Login==sellerLogin).Delete();db.Characters.Where(c=>c.Uuid==mechBuyer||c.Uuid==mechSeller).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string suffix=new string(Guid.NewGuid().ToString("N").Substring(0,8).Select(c=>char.IsDigit(c)?(char)('a'+(c-'0')):c).ToArray());
        string firstA="Wed"+suffix,firstB="Mate"+suffix,firstC="Friend"+suffix;
        string nameA=firstA+"_Alpha",nameB=firstB+"_Beta",nameC=firstC+"_Gamma",marriedB=firstB+"_Alpha",renamedA=firstA+"_Gamma";
        string login=tag+"_WedA",partnerLogin=tag+"_WedB",thirdLogin=tag+"_WedC";
        int MakeWeddingChar(string f,string l)
        {
            db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,WeddingUUID,WeddingName) VALUES (@first,@last,1000000,'','[]',0,'')",
                new DataParameter("first",f),new DataParameter("last",l));
            return db.Execute<int>("SELECT LAST_INSERT_ID()");
        }
        int payer=MakeWeddingChar(firstA,"Alpha"),partner=MakeWeddingChar(firstB,"Beta"),third=MakeWeddingChar(firstC,"Gamma"),duplicate=MakeWeddingChar(firstB,"Alpha");
        var account=NewAccount(login,login+"@example.invalid");account.Character1=payer;account.Redbucks=3000;db.Insert(account);
        var account2=NewAccount(partnerLogin,partnerLogin+"@example.invalid");account2.Character1=partner;account2.Redbucks=3000;db.Insert(account2);
        var account3=NewAccount(thirdLogin,thirdLogin+"@example.invalid");account3.Character1=third;db.Insert(account3);
        int vehicleId=db.InsertWithInt32Identity(new Vehicles{Number="W"+Guid.NewGuid().ToString("N")[..7],Holder=nameB,Model="adder",Health=1000,Fuel=100,Components="{}",Tag="null"});
        int weddingBank=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=nameB,Balance=420});
        var scope=new RenameScope{Vehicles=new[]{vehicleId},Banks=new[]{weddingBank}};
        Characters Row(int id)=>db.Characters.Single(c=>c.Uuid==id);
        int WeddingCash(int id)=>Row(id).Money.Value;
        string Holder()=>db.Vehicles.Single(v=>v.AutoId==vehicleId).Holder;
        string fault=tag+"_wedding_fault";
        WeddingResult Marry(string aLogin=null,string bLogin=null,int cash=1000000,int surname=0,string expectedA=null,string expectedB=null,RenameScope expectedScope=null)=>
            WeddingStore.Marry(db,aLogin??login,payer,expectedA??nameA,bLogin??partnerLogin,partner,expectedB??nameB,cash,surname,expectedScope??scope);
        try
        {
            Check(!Marry(aLogin:thirdLogin).Applied&&!Marry(bLogin:thirdLogin).Applied&&!Marry(cash:399999).Applied&&!Marry(cash:999999).Applied&&!Marry(surname:3).Applied,
                "marriage rejects wrong accounts, invalid surname choice and insufficient/stale cash");
            Check(!Marry(expectedA:nameA+"X").Applied&&!Marry(expectedB:nameB+"X").Applied&&WeddingCash(payer)==1000000,"marriage rejects stale names at no cost");
            Check(!Marry().Applied&&Row(partner).Lastname=="Beta"&&Holder()==nameB&&WeddingCash(payer)==1000000,"surname collision blocks the entire marriage");
            db.Characters.Where(c=>c.Uuid==duplicate).Delete();
            Check(!Marry(expectedScope:new RenameScope()).Applied&&Holder()==nameB&&WeddingCash(payer)==1000000,"stale surname asset scope denies marriage");
            Check(!WeddingStore.Marry(db,login,payer,nameA,partnerLogin,partner,nameB,1000000,0,null).Applied&&WeddingCash(payer)==1000000,
                "surname path requires a scoped asset snapshot");
            db.Characters.Where(c=>c.Uuid==third).Set(c=>c.WeddingUUID,partner).Update();
            Check(!Marry().Applied&&Row(third).WeddingUUID==partner&&WeddingCash(payer)==1000000,
                "orphan third-party relationship must be reconciled before marriage");
            db.Characters.Where(c=>c.Uuid==third).Set(c=>c.WeddingUUID,0).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={partner} AND NEW.WeddingUUID <> OLD.WeddingUUID THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced relationship failure'; END IF; END");
            try
            {
                bool failedWedding=false;try{Marry();}catch(Exception){failedWedding=true;}
                Check(failedWedding&&Row(payer).WeddingUUID==0&&Row(partner).WeddingUUID==0&&Row(partner).Lastname=="Beta"&&Holder()==nameB&&
                    db.Money.Single(m=>m.Id==weddingBank).Holder==nameB&&WeddingCash(payer)==1000000,"late marriage failure rolls back name, assets, both relationship rows and fee");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var marriageRace=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return WeddingStore.Marry(conn,login,payer,nameA,partnerLogin,partner,nameB,1000000,0,scope);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(marriageRace.Count(m=>m?.Applied==true)==1&&Row(payer).WeddingUUID==partner&&Row(partner).WeddingUUID==payer&&
                Row(payer).WeddingName==marriedB&&Row(partner).WeddingName==nameA&&Row(partner).Lastname=="Alpha"&&Holder()==marriedB&&
                db.Money.Single(m=>m.Id==weddingBank).Holder==marriedB&&WeddingCash(payer)==600000&&WeddingCash(partner)==1000000&&
                db.Accounts.Single(x=>x.Login==partnerLogin).Redbucks==3000,"marriage, accepted surname, asset references and one cash fee commit together");
            Check(!Marry().Applied&&WeddingCash(payer)==600000,"replayed marriage cannot charge again");
            Check(!WeddingStore.Divorce(db,thirdLogin,payer,nameA,partner,marriedB,600000,true).Applied&&
                !WeddingStore.Divorce(db,login,payer,nameA,third,nameC,600000,true).Applied&&
                !WeddingStore.Divorce(db,login,payer,nameA,partner,marriedB,599999,true).Applied&&WeddingCash(payer)==600000,
                "divorce rejects wrong account, wrong spouse or stale cash");
            db.Characters.Where(c=>c.Uuid==partner).Set(c=>c.WeddingUUID,third).Update();
            Check(!WeddingStore.Divorce(db,login,payer,nameA,partner,marriedB,600000,true).Applied&&Row(partner).WeddingUUID==third&&WeddingCash(payer)==600000,
                "nonreciprocal relationship cannot clear another spouse");
            db.Characters.Where(c=>c.Uuid==partner).Set(c=>c.WeddingUUID,payer).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={payer} AND NEW.money <> OLD.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced divorce debit failure'; END IF; END");
            try
            {
                bool failedWedding=false;try{WeddingStore.Divorce(db,login,payer,nameA,partner,marriedB,600000,true);}catch(Exception){failedWedding=true;}
                Check(failedWedding&&Row(payer).WeddingUUID==partner&&Row(partner).WeddingUUID==payer&&WeddingCash(payer)==600000,
                    "failed divorce fee rolls both spouse rows back");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var divorceRace=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return WeddingStore.Divorce(conn,login,payer,nameA,partner,marriedB,600000,true);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            Check(divorceRace.Count(m=>m?.Applied==true)==1&&Row(payer).WeddingUUID==0&&Row(partner).WeddingUUID==0&&
                Row(payer).WeddingName==""&&Row(partner).WeddingName==""&&WeddingCash(payer)==300000&&Row(partner).Lastname=="Alpha",
                "offline-capable solo divorce charges once, clears reciprocal links and retains surname");
            db.Characters.Where(c=>c.Uuid==payer).Set(c=>c.Money,1000000).Update();
            var choice1=WeddingStore.Marry(db,login,payer,nameA,thirdLogin,third,nameC,1000000,1,new RenameScope());
            Check(choice1.Applied&&Row(payer).Lastname=="Gamma"&&Row(third).WeddingName==renamedA&&Row(payer).WeddingUUID==third&&WeddingCash(payer)==600000,
                "accepted payer surname choice commits with both relationship rows and cash fee");
            var close=WeddingStore.Divorce(db,login,payer,renamedA,third,nameC,600000,false);
            Check(close.Applied&&WeddingCash(payer)==400000&&Row(payer).WeddingUUID==0&&Row(third).WeddingUUID==0,"nearby divorce uses fixed 200000 tariff");
            db.Characters.Where(c=>c.Uuid==payer||c.Uuid==third).Set(c=>c.Money,1000000).Update();
            var contender=await Task.WhenAll(new[]{(login,payer,renamedA),(thirdLogin,third,nameC)}.Select(x=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return WeddingStore.Marry(conn,x.Item1,x.Item2,x.Item3,partnerLogin,partner,marriedB,1000000,2,null);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            int winner=Row(partner).WeddingUUID;
            Check(contender.Count(m=>m?.Applied==true)==1&&(winner==payer||winner==third)&&Row(winner).WeddingUUID==partner&&
                WeddingCash(payer)+WeddingCash(third)==1600000&&Row(partner).Lastname=="Alpha","competing marriage proposals commit exactly one without unwanted surname");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Vehicles.Where(v=>v.AutoId==vehicleId).Delete();db.Money.Where(m=>m.Id==weddingBank).Delete();
            db.Accounts.Where(a=>a.Login==login||a.Login==partnerLogin||a.Login==thirdLogin).Delete();
            db.Characters.Where(c=>c.Uuid==payer||c.Uuid==partner||c.Uuid==third||c.Uuid==duplicate).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string owner="Release_Owner";
        int bank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=100});
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES ('Release','Owner',500,'','[]')");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES ('Release','Other',500,'','[]')");
        int other=db.Execute<int>("SELECT LAST_INSERT_ID()");
        int id=930000+uuid,releaseLot=0;
        var list="["+id+"]";
        string releasePrefix="business-release:"+id+":",fault=tag+"_release_fail";
        var token=Guid.NewGuid();
        try
        {
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
            db.Insert(new Businesses{Id=id,Owner=owner,Sellprice=10000,Type=0,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=bank,Orders="[]",Tax=1.5});
            BusinessReleaseResult Release(Guid receipt,int price=10000,int balance=100,int? tax=null,int? target=null,string name=null,string expected=null)
                =>BusinessReleaseStore.Release(db,id,target??uuid,name??owner,0,price,bank,"",balance,expected??list,receipt,tax);
            bool Unchanged()=>db.Businesses.Single(b=>b.Id==id).Owner==owner&&db.Characters.Single(c=>c.Uuid==uuid).Biz==list&&
                db.Money.Single(m=>m.Id==bank).Balance==100&&!db.GetTable<PayoutRow>().Any(r=>r.Source.StartsWith(releasePrefix));
            Check(Release(token,target:other)==null&&Release(token,name:"Release_Other")==null&&Unchanged(),"release rejects wrong owner identity");
            Check(Release(token,price:9999)==null&&Release(token,balance:99)==null&&Release(token,expected:"[]")==null&&Unchanged(),"release rejects stale price, bank or list");
            Check(Release(token,tax:100)==null&&Release(token,tax:151)==null&&Unchanged(),"foreclosure requires exact tax and insufficient balance");
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Type,(sbyte)1).Update();
            Check(Release(token)==null&&Unchanged(),"foreign bank type cannot be reset");
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Type,(sbyte)3).Update();
            releaseLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=id,CreateUUID=uuid,Title="release conflict",Text="",Image="",Time=DateTime.UtcNow.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(Release(token)==null&&Unchanged(),"active auction blocks business release");
            db.Auctions.Where(x=>x.AutoId==releaseLot).Delete();
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,"["+id+","+id+"]").Update();
            Check(Release(token,expected:"["+id+","+id+"]")==null,"release rejects duplicate ownership list");
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced release payout failure'");
            try
            {
                bool releaseFailed=false;try{Release(token);}catch(Exception){releaseFailed=true;}
                Check(releaseFailed&&Unchanged(),"failed receipt rolls back release, ownership list and reserve");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return BusinessReleaseStore.Release(conn,id,uuid,owner,0,10000,bank,"",100,list,Guid.NewGuid(),150);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var result=race.Single(r=>r!=null);
            Check(race.Count(r=>r!=null)==1&&result.CollectedTax==100&&result.Payout.Amount==8000&&result.Payout.Uuid==uuid&&
                db.Businesses.Single(b=>b.Id==id).Owner=="Государство"&&db.Characters.Single(c=>c.Uuid==uuid).Biz=="[]"&&
                db.Money.Single(m=>m.Id==bank).Balance==0&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==1&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==500,"concurrent foreclosure releases once and registers compensation without premature cash");
            Check(PayoutStore.SettleWallet(db,result.Payout.Source,uuid,500).Applied&&!PayoutStore.SettleWallet(db,result.Payout.Source,uuid,8500).Applied&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==8500,"compensation settles exactly once");
            db.Businesses.Where(b=>b.Id==id).Set(b=>b.Owner,owner).Update();
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,100).Update();
            Check(BusinessReleaseStore.Release(db,id,uuid,owner,0,10000,bank,"",100,list,Guid.Parse(result.Payout.Source.Split(':').Last()),null)==null&&db.Businesses.Single(b=>b.Id==id).Owner==owner,"old receipt cannot release reacquired business");
            var second=Release(Guid.NewGuid());
            Check(second!=null&&second.CollectedTax==0&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==2,"later reacquisition receives distinct admin compensation");
            string tradeLogin=tag+"_bizsale",products="[\"preserved-stock\"]",orders="[\"preserved-order\"]";
            var saleAccount=NewAccount(tradeLogin,tradeLogin+"@example.invalid");saleAccount.Character1=uuid;saleAccount.Viplvl=3;db.Insert(saleAccount);
            var wrongAccount=NewAccount(tradeLogin+"_other",tradeLogin+"_other@example.invalid");wrongAccount.Character1=other;wrongAccount.Viplvl=3;db.Insert(wrongAccount);
            try
            {
                db.Businesses.Where(b=>b.Id==id).Set(b=>b.Owner,owner).Set(b=>b.Products,products).Set(b=>b.Orders,orders).Update();
                db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
                db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,1000).Update();
                var saleToken=Guid.NewGuid();
                BusinessReleaseResult Sell(Guid op,string account=null,int vip=3,int quote=5000,bool online=true,int price=10000,string ownerList=null,string stock=null,string order=null)
                    =>BusinessReleaseStore.SellToGovernment(db,id,uuid,owner,0,price,bank,"",1000,ownerList??list,op,account??tradeLogin,vip,quote,online,stock??products,order??orders);
                bool SaleUnchanged()=>db.Businesses.Single(b=>b.Id==id).Owner==owner&&db.Businesses.Single(b=>b.Id==id).Products==products&&
                    db.Businesses.Single(b=>b.Id==id).Orders==orders&&db.Characters.Single(c=>c.Uuid==uuid).Biz==list&&
                    db.Money.Single(m=>m.Id==bank).Balance==1000&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==2;
                Check(Enumerable.Range(0,6).Select(v=>BusinessReleaseStore.SaleCompensation(10000,v)).SequenceEqual(new[]{4000,4000,4000,5000,6000,6000})&&
                    BusinessReleaseStore.SaleCompensation(10000,6)==0,"government business sale uses exact six VIP tiers and rejects invalid tier");
                var businessQuotes=new PropertySaleIntentStore();var houseQuotes=new PropertySaleIntentStore();
                Check(businessQuotes.Issue(uuid,owner,id,0,10000,6,1,now)==null,"invalid VIP cannot issue business quote");
                var oldQuote=businessQuotes.Issue(uuid,owner,id,0,10000,3,1,now);
                var latestQuote=businessQuotes.Issue(uuid,owner,id+1,0,10000,3,1,now);
                var homeQuote=houseQuotes.Issue(uuid,owner,id+1,0,10000,3,1,now);
                Check(businessQuotes.Take(uuid,oldQuote.Token,now)==null&&businessQuotes.Take(uuid,homeQuote.Token,now)==null&&businessQuotes.Take(other,latestQuote.Token,now)==null,
                    "business callback cannot consume an older, house, or foreign intent");
                var accepted=businessQuotes.Take(uuid,latestQuote.Token,now);
                Check(accepted==latestQuote&&businessQuotes.Take(uuid,latestQuote.Token,now)==null&&accepted.Matches(uuid,owner,id+1,0,10000,3,1,now)&&
                    !accepted.Matches(uuid,owner,id,0,10000,3,1,now)&&!accepted.Matches(uuid,owner,id+1,0,10000,3,2,now)&&
                    !accepted.Matches(uuid,owner,id+1,0,9999,3,1,now)&&!accepted.Matches(uuid,owner,id+1,0,10000,4,1,now),
                    "business confirmation is one-time and bound to the exact selected asset, epoch, price and VIP");
                var late=businessQuotes.Issue(uuid,owner,id,0,10000,3,2,now);
                Check(businessQuotes.Take(uuid,late.Token,now.AddMinutes(3))==null,"expired business intent denied");
                Check(Sell(saleToken,account:tradeLogin+"_other")==null&&Sell(saleToken,online:false)==null&&SaleUnchanged(),"business sale requires online exact owning account");
                Check(Sell(saleToken,vip:4,quote:6000)==null&&Sell(saleToken,vip:6,quote:10000)==null&&Sell(saleToken,quote:5001)==null&&SaleUnchanged(),"business sale rejects stale or invalid VIP and wrong compensation");
                Check(Sell(saleToken,price:20000,quote:10000)==null&&Sell(saleToken,ownerList:"[]")==null&&SaleUnchanged(),"business sale rejects stale asset price and owner list");
                Check(Sell(saleToken,stock:"[]")==null&&Sell(saleToken,order:"[]")==null&&SaleUnchanged(),"business sale rejects stale product and order snapshots");
                var saleLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=id,CreateUUID=uuid,Title="voluntary conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
                try{Check(Sell(saleToken)==null&&SaleUnchanged(),"active auction blocks voluntary business sale");}
                finally{db.Auctions.Where(x=>x.AutoId==saleLot).Delete();}

                db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced business sale receipt failure'");
                try
                {
                    bool saleFailed=false;try{Sell(saleToken);}catch(Exception){saleFailed=true;}
                    Check(saleFailed&&SaleUnchanged(),"business sale receipt failure restores ownership, list, stock and reserve");
                }
                finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
                var sales=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                    using var conn=new ServerBD("MainDB");
                    try{return BusinessReleaseStore.SellToGovernment(conn,id,uuid,owner,0,10000,bank,"",1000,list,saleToken,tradeLogin,3,5000,true,products,orders);}
                    catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
                })));
                var voluntary=sales.Single(s=>s!=null);
                Check(voluntary.Payout.Amount==5000&&voluntary.Payout.Detail=="government business sale"&&voluntary.CollectedTax==0&&
                    db.Businesses.Single(b=>b.Id==id).Owner=="Государство"&&db.Businesses.Single(b=>b.Id==id).Products==products&&db.Businesses.Single(b=>b.Id==id).Orders==orders&&
                    db.Characters.Single(c=>c.Uuid==uuid).Biz=="[]"&&db.Money.Single(m=>m.Id==bank).Balance==0&&
                    db.Characters.Single(c=>c.Uuid==uuid).Money==8500&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==3,
                    "concurrent business sale of fully funded reserve commits once without changing stock or cash prematurely");
                Check(PayoutStore.SettleWallet(db,voluntary.Payout.Source,uuid,8500).Applied&&!PayoutStore.SettleWallet(db,voluntary.Payout.Source,uuid,13500).Applied,"business sale payout settles once");
                db.Businesses.Where(b=>b.Id==id).Set(b=>b.Owner,owner).Update();db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
                db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,1000).Update();
                Check(Sell(saleToken)==null&&db.Businesses.Single(b=>b.Id==id).Owner==owner&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==3,
                    "old business sale receipt cannot release a later reacquisition");
                Check(Sell(Guid.NewGuid())?.Payout.Amount==5000&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==4,
                    "later legitimate business sale gets a distinct payout");
            }
            finally{db.Accounts.Where(a=>a.Login==tradeLogin||a.Login==tradeLogin+"_other").Delete();}

        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.GetTable<PayoutRow>().Where(r=>r.Source.StartsWith(releasePrefix)).Delete();
            if(releaseLot>0)db.Auctions.Where(x=>x.AutoId==releaseLot).Delete();
            db.Businesses.Where(b=>b.Id==id).Delete();db.Money.Where(m=>m.Id==bank).Delete();
            db.Characters.Where(c=>c.Uuid==uuid||c.Uuid==other).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        string login=tag+"_house",owner="Release_Home",roommates="{\"Release_Guest\":{\"isFurniture\":true}}";
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES ('Release','Home',100,'','[]')");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var acc=NewAccount(login,login+"@example.invalid");acc.Character1=uuid;acc.Viplvl=3;db.Insert(acc);
        int bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=10});
        int id=940000+uuid,garage=id+1,homeLot=0;
        string sid=id.ToString(),releasePrefix="house-release:"+id+":",fault=tag+"_home_fail";
        var token=Guid.NewGuid();
        var scope=new HouseReleaseSnapshot{Id=id,Owner=owner,Uuid=uuid,Login=login,Type=2,Price=10000,BankId=bank,BankHolder="",Balance=10,
            Roommates=roommates,GarageId=garage,GarageBaseType=1,GarageUpgrade=2,GarageSlots="{\"0\":123}",Rate=0.5,Tax=50,Vip=3,Online=true};
        try
        {
            db.Insert(new Garages{Id=garage,Type=1,Position="{}",Rotation="{}",Upgraded=2,CarSlots=scope.GarageSlots});
            db.Insert(new Houses{Id=sid,Owner=owner,Type=2,Position="{}",Price=10000,Garage=garage,Bank=bank,Roommates=roommates,Healkit=1,Alarm=1});
            bool Unchanged()=>db.Houses.Single(h=>h.Id==sid).Owner==owner&&db.Houses.Single(h=>h.Id==sid).Roommates==roommates&&
                db.Money.Single(m=>m.Id==bank).Balance==10&&db.Garages.Single(g=>g.Id==garage).Upgraded==2&&
                db.Garages.Single(g=>g.Id==garage).CarSlots==scope.GarageSlots&&!db.GetTable<PayoutRow>().Any(r=>r.Source.StartsWith(releasePrefix));
            Check(Enumerable.Range(0,6).Select(v=>HouseReleaseStore.Compensation(10000,v,true)).SequenceEqual(new[]{6000,6500,7000,7500,8000,8000})&&
                HouseReleaseStore.Compensation(10000,5,false)==6000&&HouseReleaseStore.Compensation(10000,6,true)==0,"house release preserves online VIP and offline base compensation");
            scope.Uuid=uuid+1;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects wrong character");scope.Uuid=uuid;
            scope.Login=login+"_wrong";Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects wrong account");scope.Login=login;
            scope.Price=9999;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale property price");scope.Price=10000;
            scope.Roommates="{}";Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale roommate snapshot");scope.Roommates=roommates;
            scope.Balance=9;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale reserve balance");scope.Balance=10;
            scope.Vip=4;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale online VIP");scope.Vip=3;
            scope.Tax=51;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale tax");scope.Tax=50;
            scope.GarageUpgrade=1;Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects stale garage state");scope.GarageUpgrade=2;
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Type,(sbyte)3).Update();
            Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"house release rejects foreign bank type");
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Type,(sbyte)2).Update();
            homeLot=db.InsertWithInt32Identity(new Auctions{Type=0,ElementId=id,CreateUUID=uuid,Title="home conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            Check(HouseReleaseStore.Release(db,scope,token)==null&&Unchanged(),"active auction blocks house release");
            db.Auctions.Where(x=>x.AutoId==homeLot).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced home payout failure'");
            try
            {
                bool homeFailed=false;try{HouseReleaseStore.Release(db,scope,token);}catch(Exception){homeFailed=true;}
                Check(homeFailed&&Unchanged()&&db.Houses.Single(h=>h.Id==sid).Healkit==1&&db.Houses.Single(h=>h.Id==sid).Alarm==1,"failed payout rolls back house, occupants, garage and reserve");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return HouseReleaseStore.Release(conn,scope,Guid.NewGuid());}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var result=race.Single(x=>x!=null);
            Check(result.CollectedTax==10&&result.Payout.Amount==7500&&db.Houses.Single(h=>h.Id==sid).Owner==""&&db.Houses.Single(h=>h.Id==sid).Roommates=="{}"&&
                db.Houses.Single(h=>h.Id==sid).Healkit==0&&db.Houses.Single(h=>h.Id==sid).Alarm==0&&db.Garages.Single(g=>g.Id==garage).Upgraded==-1&&
                db.Garages.Single(g=>g.Id==garage).CarSlots=="{}"&&db.Money.Single(m=>m.Id==bank).Balance==0&&
                db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==1&&db.Characters.Single(c=>c.Uuid==uuid).Money==100,"concurrent house release commits full state and one payout");
            Check(PayoutStore.SettleWallet(db,result.Payout.Source,uuid,100).Applied&&!PayoutStore.SettleWallet(db,result.Payout.Source,uuid,7600).Applied,"house compensation settles once");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,owner).Set(h=>h.Type,7).Set(h=>h.Roommates,"{}").Update();
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,10).Update();
            scope.Type=7;scope.Roommates="{}";scope.GarageUpgrade=-1;scope.GarageSlots="{}";scope.Online=false;
            Check(HouseReleaseStore.Release(db,scope,Guid.Parse(result.Payout.Source.Split(':').Last()))==null&&db.Houses.Single(h=>h.Id==sid).Owner==owner,"old receipt rejects releasing reacquired parking");
            var parking=HouseReleaseStore.Release(db,scope,Guid.NewGuid());
            Check(parking!=null&&parking.Payout.Amount==6000&&db.Houses.Single(h=>h.Id==sid).Owner==""&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==2,"parking foreclosure uses offline compensation and a distinct receipt");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,owner).Set(h=>h.Type,2).Set(h=>h.Garage,0).Update();
            scope.Type=2;scope.GarageId=0;scope.Balance=0;
            var noGarage=HouseReleaseStore.Release(db,scope,Guid.NewGuid());
            Check(noGarage!=null&&noGarage.CollectedTax==0&&noGarage.Payout.Amount==6000&&db.Houses.Single(h=>h.Id==sid).Owner==""&&
                db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==3,"home without garage forecloses with zero collected tax");
            Check(Enumerable.Range(0,6).Select(v=>HouseReleaseStore.SaleCompensation(10000,v)).SequenceEqual(new[]{4000,4000,4000,5000,6000,6000})&&
                HouseReleaseStore.SaleCompensation(10000,6)==0,"government sale preserves all six VIP tariffs");
            var quotes=new PropertySaleIntentStore();
            var issued=quotes.Issue(uuid,owner,id,2,10000,3,7,now);
            var fresh=quotes.Issue(uuid,owner,id,2,10000,3,8,now);
            Check(issued!=null&&fresh!=null&&issued.Token!=fresh.Token&&quotes.Take(uuid,issued.Token,now)==null&&
                quotes.Take(uuid+1,fresh.Token,now)==null,"old and foreign sale callbacks cannot consume new quote");
            var confirmed=quotes.Take(uuid,fresh.Token,now);
            Check(confirmed==fresh&&quotes.Take(uuid,fresh.Token,now)==null&&confirmed.Matches(uuid,owner,id,2,10000,3,8,now)&&
                !confirmed.Matches(uuid,owner,id,2,10000,3,9,now)&&!confirmed.Matches(uuid,"Foreign_Owner",id,2,10000,3,8,now)&&!confirmed.Matches(uuid,owner,id+1,2,10000,3,8,now)&&
                !confirmed.Matches(uuid,owner,id,2,10001,3,8,now)&&!confirmed.Matches(uuid,owner,id,2,10000,4,8,now),
                "sale quote is one-time and cannot accept a changed asset, ownership epoch, price or tier");
            var expired=quotes.Issue(uuid,owner,id,2,10000,3,9,now);
            Check(quotes.Take(uuid,expired.Token,now.AddMinutes(3))==null,"expired sale quote cannot be accepted");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,owner).Set(h=>h.Garage,garage).Set(h=>h.Roommates,roommates).Set(h=>h.Alarm,(sbyte)1).Update();
            db.Garages.Where(g=>g.Id==garage).Set(g=>g.Upgraded,2).Set(g=>g.CarSlots,"{\"0\":123}").Update();
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,1000).Update();
            scope.GarageId=garage;scope.Roommates=roommates;scope.GarageUpgrade=2;scope.GarageSlots="{\"0\":123}";
            scope.Balance=1000;scope.Online=true;scope.Vip=3;scope.Mode=HouseReleaseMode.GovernmentSale;scope.QuotedAmount=5000;scope.Tax=0;scope.Rate=0;
            bool SaleUnchanged()=>db.Houses.Single(h=>h.Id==sid).Owner==owner&&db.Houses.Single(h=>h.Id==sid).Roommates==roommates&&
                db.Garages.Single(g=>g.Id==garage).Upgraded==2&&db.Money.Single(m=>m.Id==bank).Balance==1000&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==3;
            var saleToken=Guid.NewGuid();
            scope.QuotedAmount=5001;Check(HouseReleaseStore.Release(db,scope,saleToken)==null&&SaleUnchanged(),"government sale rejects changed compensation quote");scope.QuotedAmount=5000;
            scope.Online=false;Check(HouseReleaseStore.Release(db,scope,saleToken)==null&&SaleUnchanged(),"government sale requires online confirmation");scope.Online=true;
            scope.Vip=4;scope.QuotedAmount=6000;Check(HouseReleaseStore.Release(db,scope,saleToken)==null&&SaleUnchanged(),"government sale rejects stale VIP even when tariff matches");scope.Vip=3;scope.QuotedAmount=5000;
            scope.Price=20000;scope.QuotedAmount=10000;Check(HouseReleaseStore.Release(db,scope,saleToken)==null&&SaleUnchanged(),"government sale rejects stale property price");scope.Price=10000;scope.QuotedAmount=5000;
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced sale payout failure'");
            try
            {
                bool saleFailed=false;try{HouseReleaseStore.Release(db,scope,saleToken);}catch(Exception){saleFailed=true;}
                Check(saleFailed&&SaleUnchanged()&&db.Houses.Single(h=>h.Id==sid).Alarm==1,"failed voluntary sale receipt rolls back source state");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var sales=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return HouseReleaseStore.Release(conn,scope,saleToken);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var voluntary=sales.Single(x=>x!=null);
            Check(voluntary.Payout.Amount==5000&&voluntary.Payout.Detail=="government house sale"&&voluntary.CollectedTax==0&&
                db.Money.Single(m=>m.Id==bank).Balance==0&&db.Houses.Single(h=>h.Id==sid).Owner==""&&db.Garages.Single(g=>g.Id==garage).Upgraded==-1&&
                db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==4&&db.Characters.Single(c=>c.Uuid==uuid).Money==7600,"government sale with fully paid reserve releases once and registers one payout");
            Check(PayoutStore.SettleWallet(db,voluntary.Payout.Source,uuid,7600).Applied&&!PayoutStore.SettleWallet(db,voluntary.Payout.Source,uuid,12600).Applied,"government sale payout settles once");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,owner).Set(h=>h.Roommates,"{}").Update();
            db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,200).Update();
            scope.GarageUpgrade=-1;scope.GarageSlots="{}";scope.Roommates="{}";scope.Balance=200;
            Check(HouseReleaseStore.Release(db,scope,saleToken)==null&&db.Houses.Single(h=>h.Id==sid).Owner==owner,"sale receipt cannot seize later reacquisition");
            scope.Mode=HouseReleaseMode.AdminRevoke;scope.Online=false;scope.QuotedAmount=0;scope.Vip=0;
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={bank} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced admin reserve failure'; END IF; END");
            try
            {
                bool revokeFailed=false;try{HouseReleaseStore.Release(db,scope,Guid.NewGuid());}catch(Exception){revokeFailed=true;}
                Check(revokeFailed&&db.Houses.Single(h=>h.Id==sid).Owner==owner&&db.Money.Single(m=>m.Id==bank).Balance==200&&
                    db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==4,"failed admin reserve reset rolls ownership back without payout");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var revoke=HouseReleaseStore.Release(db,scope,Guid.NewGuid());
            Check(revoke!=null&&revoke.Payout==null&&revoke.CollectedTax==0&&db.Houses.Single(h=>h.Id==sid).Owner==""&&
                db.Money.Single(m=>m.Id==bank).Balance==0&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==4&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==12600,"admin revoke clears exact property and reserve without inventing a payout");
            db.Houses.Where(h=>h.Id==sid).Set(h=>h.Owner,owner).Set(h=>h.Type,7).Update();
            scope.Type=7;scope.Mode=HouseReleaseMode.GovernmentSale;scope.Online=true;scope.Vip=3;scope.QuotedAmount=5000;scope.Balance=0;
            var parkingSale=HouseReleaseStore.Release(db,scope,Guid.NewGuid());
            Check(parkingSale!=null&&parkingSale.Payout.Amount==5000&&parkingSale.Payout.Detail=="government parking sale"&&
                parkingSale.CollectedTax==0&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(releasePrefix))==5,"parking voluntary sale uses its own payout detail");



        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<PayoutRow>().Where(r=>r.Source.StartsWith(releasePrefix)).Delete();
            if(homeLot>0)db.Auctions.Where(x=>x.AutoId==homeLot).Delete();db.Houses.Where(h=>h.Id==sid).Delete();db.Garages.Where(g=>g.Id==garage).Delete();
            db.Money.Where(m=>m.Id==bank).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==uuid).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string owner="Delete_Business",products="[\"stock\"]",orders="[\"order\"]";
        string login=tag+"_delete",fault=tag+"_deletebiz_fail";
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES ('Delete','Business',123,'','[]')");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz) VALUES ('Delete','Other',200,'','[]')");
        int other=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var acc=NewAccount(login,login+"@example.invalid");acc.Character1=uuid;db.Insert(acc);
        var otherAcc=NewAccount(login+"_other",login+"_other@example.invalid");otherAcc.Character1=other;db.Insert(otherAcc);
        int targetBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=250}),otherBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=10});
        int id=950000+uuid*2,otherId=id+1,deleteLot=0,history=0;
        string list="["+id+","+otherId+"]",rest="["+otherId+"]",deletePrefix="business-delete:"+id+":";
        var snapshot=new BusinessDeleteSnapshot{Id=id,Owner=owner,Uuid=uuid,Login=login,Type=6,Price=10000,BankId=targetBank,BankHolder="",Balance=250,OwnerBusinesses=list,Products=products,Orders=orders};
        try
        {
            void Create(string holder)=>db.Insert(new Businesses{Id=id,Owner=holder,Sellprice=10000,Type=6,Products=products,Enterpoint="{}",Unloadpoint="{}",Money=targetBank,Orders=orders});
            Create(owner);
            db.Insert(new Businesses{Id=otherId,Owner=owner,Sellprice=100,Type=6,Products="[]",Enterpoint="{}",Unloadpoint="{}",Money=otherBank,Orders="[]"});
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
            db.Insert(new Weapons{Id=id,Name="virtual catalog",WeaponsColumn="{}",Lastserial=42});
            db.Insert(new Weapons{Id=otherId,Name="unrelated virtual catalog",WeaponsColumn="{}",Lastserial=11});
            history=db.InsertWithInt32Identity(new Businesshistories{Bizid=id,Date=now,Uuid=uuid,Item="test",Price=1});
            bool Unchanged()=>db.Businesses.Single(b=>b.Id==id).Owner==owner&&db.Characters.Single(c=>c.Uuid==uuid).Biz==list&&
                db.Weapons.Single(w=>w.Id==id).Lastserial==42&&db.Money.Single(m=>m.Id==targetBank).Balance==250&&
                !db.GetTable<PayoutRow>().Any(r=>r.Source.StartsWith(deletePrefix));
            var token=Guid.NewGuid();
            snapshot.Login=login+"_other";Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects foreign account");snapshot.Login=login;
            snapshot.Uuid=other;Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects foreign character");snapshot.Uuid=uuid;
            snapshot.Price=9999;Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects stale price");snapshot.Price=10000;
            snapshot.OwnerBusinesses=rest;Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects stale owner list");snapshot.OwnerBusinesses=list;
            snapshot.Products="[]";Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects stale stock");snapshot.Products=products;
            snapshot.Orders="[]";Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects stale orders");snapshot.Orders=orders;
            snapshot.Balance=251;Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects stale reserve");snapshot.Balance=250;
            db.Money.Where(m=>m.Id==targetBank).Set(m=>m.Type,(sbyte)1).Update();
            Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete refuses foreign bank type");
            db.Money.Where(m=>m.Id==targetBank).Set(m=>m.Type,(sbyte)3).Update();

            db.Businesses.Where(b=>b.Id==otherId).Set(b=>b.Money,targetBank).Update();
            Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete rejects shared reserve");db.Businesses.Where(b=>b.Id==otherId).Set(b=>b.Money,otherBank).Update();
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"["+id+"]").Update();
            Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete refuses conflicting claimant");db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"[]").Update();
            deleteLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=id,CreateUUID=uuid,Title="delete conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&Unchanged(),"business delete cannot remove active auction");
            db.Auctions.Where(x=>x.AutoId==deleteLot).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced deletion receipt failure'");
            try
            {
                bool businessDeleteFailed=false;try{BusinessDeleteStore.Delete(db,snapshot,token);}catch(Exception){businessDeleteFailed=true;}
                Check(businessDeleteFailed&&Unchanged(),"business deletion payout failure restores asset, virtual catalog, list and reserve");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var deletion=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return BusinessDeleteStore.Delete(conn,snapshot,token);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=deletion.Single(r=>r!=null);
            Check(done.Payout.Amount==10000&&done.Payout.Uuid==uuid&&done.Businesses.SequenceEqual(new[]{otherId})&&
                !db.Businesses.Any(b=>b.Id==id)&&!db.Weapons.Any(w=>w.Id==id)&&db.Characters.Single(c=>c.Uuid==uuid).Biz==rest&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==123&&db.Money.Single(m=>m.Id==targetBank).Balance==0&&
                db.Businesses.Any(b=>b.Id==otherId)&&db.Weapons.Single(w=>w.Id==otherId).Lastserial==11&&db.Money.Single(m=>m.Id==otherBank).Balance==10&&
                db.Businesshistory.Any(h=>h.Autoid==history)&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(deletePrefix))==1,
                "business deletion commits once preserving unrelated store, reserve and history");
            Check(PayoutStore.SettleWallet(db,done.Payout.Source,uuid,123).Applied&&!PayoutStore.SettleWallet(db,done.Payout.Source,uuid,10123).Applied,"business deletion compensation settles exactly once");
            Create(owner);db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();db.Money.Where(m=>m.Id==targetBank).Set(m=>m.Balance,250).Update();
            Check(BusinessDeleteStore.Delete(db,snapshot,token)==null&&db.Businesses.Any(b=>b.Id==id),"old deletion receipt cannot delete recreated private business");
            var newer=BusinessDeleteStore.Delete(db,snapshot,Guid.NewGuid());
            Check(newer?.Payout.Amount==10000&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(deletePrefix))==2,"legitimate recreated business receives distinct deletion receipt");
            Create("Государство");snapshot.Owner="Государство";snapshot.Uuid=0;snapshot.Login=null;snapshot.OwnerBusinesses=null;snapshot.Balance=0;
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"["+id+"]").Update();
            Check(BusinessDeleteStore.Delete(db,snapshot,Guid.NewGuid())==null&&db.Businesses.Any(b=>b.Id==id),"government deletion rejects a conflicting user claim");
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"[]").Update();
            var gov=BusinessDeleteStore.Delete(db,snapshot,Guid.NewGuid());
            Check(gov!=null&&gov.Payout==null&&!db.Businesses.Any(b=>b.Id==id)&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(deletePrefix))==2,
                "government deletion succeeds without character or compensation");
            Create(owner);db.Businesses.Where(b=>b.Id==id).Set(b=>b.Sellprice,0).Set(b=>b.Type,0).Update();
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update();
            db.Insert(new Weapons{Id=id,Name="unrelated to ordinary shop",WeaponsColumn="{}",Lastserial=7});
            snapshot.Owner=owner;snapshot.Uuid=uuid;snapshot.Login=login;snapshot.OwnerBusinesses=list;snapshot.Price=0;snapshot.Type=0;
            var free=BusinessDeleteStore.Delete(db,snapshot,Guid.NewGuid());
            Check(free!=null&&free.Payout==null&&!db.Businesses.Any(b=>b.Id==id)&&db.Weapons.Single(w=>w.Id==id).Lastserial==7&&
                db.Characters.Single(c=>c.Uuid==uuid).Biz==rest&&db.GetTable<PayoutRow>().Count(r=>r.Source.StartsWith(deletePrefix))==2,
                "zero-price ordinary business deletion preserves unrelated virtual record and creates no imaginary payout");

        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<PayoutRow>().Where(r=>r.Source.StartsWith(deletePrefix)).Delete();
            if(deleteLot>0)db.Auctions.Where(a=>a.AutoId==deleteLot).Delete();
            db.Businesshistory.Where(h=>h.Autoid==history).Delete();db.Weapons.Where(w=>w.Id==id||w.Id==otherId).Delete();
            db.Businesses.Where(b=>b.Id==id||b.Id==otherId).Delete();db.Money.Where(m=>m.Id==targetBank||m.Id==otherBank).Delete();
            db.Characters.Where(c=>c.Uuid==uuid||c.Uuid==other).Delete();db.Accounts.Where(a=>a.Login==login||a.Login==login+"_other").Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string owner="Clear_Target";
        string login=tag+"_clear",fault=tag+"_clear_fault",clearPending=tag+"_clear_pending";
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Clear','Actor',100,'','[]',9)");
        int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz,adminlvl,sim,hotel,hotelleft,PetName) VALUES ('Clear','Target',500,'','[]',0,8000000,1,10,'Pet')");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Clear','Other',200,'','[]',0)");
        int other=db.Execute<int>("SELECT LAST_INSERT_ID()");
        int sim=8000000+uuid%10000;db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Sim,sim).Update();
        var account=NewAccount(login,login+"@example.invalid");account.Character1=uuid;account.Character2=other;account.Redbucks=1234;db.Insert(account);
        int personal=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=900});
        int reserve1=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=250}),reserve2=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=300});
        int id=960000+uuid*2,id2=id+1,clearLot=0,clearItem=0,clearVehicle=0;
        string list="["+id+","+id2+"]",clearHouseId=(id+2).ToString();
        var s1=new AdminClearBusinessSnapshot{Id=id,Type=0,Price=10000,BankId=reserve1,BankHolder="",Balance=250,Products="[]",Orders="[]"};
        var s2=new AdminClearBusinessSnapshot{Id=id2,Type=1,Price=20000,BankId=reserve2,BankHolder="",Balance=300,Products="[]",Orders="[]"};
        var scope=new AdminClearCoreSnapshot{Uuid=uuid,Owner=owner,Login=login,ActorUuid=actor,ActorRank=9,TargetRank=0,ExpectedCash=500,
            ExpectedRedbucks=1234,PersonalBank=personal,PersonalBalance=900,ExpectedSim=sim,OwnerBusinesses=list,Businesses=new[]{s1,s2}};
        try
        {
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Set(c=>c.Bank,personal).Update();
            db.Insert(new Businesses{Id=id,Owner=owner,Type=0,Sellprice=10000,Money=reserve1,Products="[]",Orders="[]",Enterpoint="{}",Unloadpoint="{}"});
            db.Insert(new Businesses{Id=id2,Owner=owner,Type=1,Sellprice=20000,Money=reserve2,Products="[]",Orders="[]",Enterpoint="{}",Unloadpoint="{}"});
            bool Unchanged()=>db.Businesses.Single(b=>b.Id==id).Owner==owner&&db.Businesses.Single(b=>b.Id==id2).Owner==owner&&
                db.Characters.Single(c=>c.Uuid==uuid).Biz==list&&db.Characters.Single(c=>c.Uuid==uuid).Money==500&&
                db.Characters.Single(c=>c.Uuid==uuid).Sim==sim&&db.Accounts.Single(a=>a.Login==login).Redbucks==1234&&
                db.Money.Single(m=>m.Id==personal).Balance==900&&db.Money.Single(m=>m.Id==reserve1).Balance==250&&db.Money.Single(m=>m.Id==reserve2).Balance==300;
            scope.ActorRank=8;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects stale actor authority");scope.ActorRank=9;
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Adminlvl,9).Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects equal or higher target administrator");
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Adminlvl,0).Update();
            scope.Owner="Clear_Other";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects mismatched target");scope.Owner=owner;
            scope.Login=login+"_wrong";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects wrong owning account");scope.Login=login;
            scope.Businesses=new[]{s1};Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects incomplete business scope");scope.Businesses=new[]{s1,s2};
            s2.Price=19999;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects stale second asset without touching first");s2.Price=20000;
            scope.ExpectedCash=501;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects stale cash");scope.ExpectedCash=500;
            scope.ExpectedRedbucks=1;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects stale account balance");scope.ExpectedRedbucks=1234;
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"["+id+"]").Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear rejects conflicting owner list");db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Biz,"[]").Update();
            db.Businesses.Where(b=>b.Id==id2).Set(b=>b.Money,reserve1).Update();s2.BankId=reserve1;s2.Balance=250;
            Check(AdminClearCoreStore.Clear(db,scope)==null&&db.Businesses.Single(b=>b.Id==id).Owner==owner,"bulk clear rejects shared business reserve");
            db.Businesses.Where(b=>b.Id==id2).Set(b=>b.Money,reserve2).Update();s2.BankId=reserve2;s2.Balance=300;
            PayoutStore.Enqueue(db,clearPending,uuid,99,false);
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses existing unpaid obligation");
            db.GetTable<PayoutRow>().Where(r=>r.Source==clearPending).Delete();
            string caseRound=Guid.NewGuid().ToString("N");db.Insert(new CaseRewardRow{RoundId=caseRound,Index=0,Uuid=uuid,Payload="{}",Created=now});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses unfinished case reward");
            db.GetTable<CaseRewardRow>().Where(r=>r.RoundId==caseRound).Delete();
            db.Insert(new SapperRoundRow{Login=login,Id=Guid.NewGuid().ToString("N"),Stake=1,Mines="[]",Settled=false});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses unfinished account round");
            db.GetTable<SapperRoundRow>().Where(r=>r.Login==login).Delete();
            uint currentRound=db.Lottery.Select(l=>l.Number).Single();
            uint ticketNumber=(db.LotteryPlayers.Where(t=>t.Number==currentRound).Select(t=>(uint?)t.Ticket).Max()??0)+1;
            db.Insert(new LotteryPlayers{Number=currentRound,Ticket=ticketNumber,Player=uuid});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses live lottery ticket");
            db.LotteryPlayers.Where(t=>t.Number==currentRound&&t.Ticket==ticketNumber&&t.Player==uuid).Delete();
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Sim,sim).Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses conflicting installed SIM");
            db.Characters.Where(c=>c.Uuid==other).Set(c=>c.Sim,-1).Update();
            db.Money.Where(m=>m.Id==personal).Set(m=>m.Holder,"Foreign_Owner").Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses foreign personal bank");
            db.Money.Where(m=>m.Id==personal).Set(m=>m.Holder,owner).Update();

            clearLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=id,CreateUUID=uuid,Title="clear conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk clear refuses active escrow");
            db.Auctions.Where(x=>x.AutoId==clearLot).Delete();
            db.Insert(new Houses{Id=clearHouseId,Owner=owner,Type=1,Position="{}",Price=100,Garage=0,Bank=0,Roommates="{}"});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"core clear fails closed on unsupported house scope");
            db.Houses.Where(h=>h.Id==clearHouseId).Delete();
            clearVehicle=db.InsertWithInt32Identity(new Vehicles{Number="CLR123",Holder=owner,Model="test",Health=100,Fuel=50,Components="{}",Tag=""});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"core clear fails closed on unsupported vehicle scope");
            db.Vehicles.Where(v=>v.AutoId==clearVehicle).Delete();
            clearItem=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+uuid,Location="inventory",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"core clear fails closed on unsupported inventory scope");
            db.ItemsData.Where(i=>i.AutoId==clearItem).Delete();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON money FOR EACH ROW BEGIN IF OLD.id={reserve2} AND NEW.balance<>OLD.balance THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced late bulk clear failure'; END IF; END");
            try
            {
                bool resetFailed=false;try{AdminClearCoreStore.Clear(db,scope);}catch(Exception){resetFailed=true;}
                Check(resetFailed&&Unchanged(),"late reserve failure rolls back every business, account and cash mutation");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON accounts FOR EACH ROW BEGIN IF OLD.login='{login}' AND NEW.redbucks<>OLD.redbucks THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced final account reset failure'; END IF; END");
            try
            {
                bool accountResetFailed=false;try{AdminClearCoreStore.Clear(db,scope);}catch(Exception){accountResetFailed=true;}
                Check(accountResetFailed&&Unchanged(),"final account reset failure rolls back cash, SIM, both businesses and all reserves");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return AdminClearCoreStore.Clear(conn,scope);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=race.Single(x=>x!=null);
            Check(done.ReleasedBusinesses.SequenceEqual(new[]{id,id2})&&done.ReleasedSim==sim&&
                db.Businesses.Where(b=>b.Id==id||b.Id==id2).All(b=>b.Owner=="Государство")&&db.Characters.Single(c=>c.Uuid==uuid).Biz=="[]"&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==0&&db.Characters.Single(c=>c.Uuid==uuid).Sim==-1&&db.Characters.Single(c=>c.Uuid==uuid).Hotel==-1&&
                db.Characters.Single(c=>c.Uuid==uuid).PetName=="null"&&db.Accounts.Single(a=>a.Login==login).Redbucks==0&&
                db.Money.Where(m=>m.Id==personal||m.Id==reserve1||m.Id==reserve2).All(m=>m.Balance==0)&&
                db.Characters.Single(c=>c.Uuid==other).Money==200&&!db.GetTable<PayoutRow>().Any(r=>r.Uuid==uuid),
                "bulk core clear commits all businesses and exact balances once with no refund");
            Check(AdminClearCoreStore.Clear(db,scope)==null&&db.Characters.Single(c=>c.Uuid==uuid).Money==0,"old bulk clear snapshot cannot repeat");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<PayoutRow>().Where(r=>r.Source==clearPending).Delete();
            db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid).Delete();db.GetTable<SapperRoundRow>().Where(r=>r.Login==login).Delete();db.LotteryPlayers.Where(t=>t.Player==uuid).Delete();
            if(clearLot>0)db.Auctions.Where(a=>a.AutoId==clearLot).Delete();if(clearVehicle>0)db.Vehicles.Where(v=>v.AutoId==clearVehicle).Delete();
            if(clearItem>0)db.ItemsData.Where(i=>i.AutoId==clearItem).Delete();db.Houses.Where(h=>h.Id==clearHouseId).Delete();
            db.Businesses.Where(b=>b.Id==id||b.Id==id2).Delete();db.Money.Where(m=>m.Id==personal||m.Id==reserve1||m.Id==reserve2).Delete();
            db.Characters.Where(c=>c.Uuid==uuid||c.Uuid==actor||c.Uuid==other).Delete();db.Accounts.Where(a=>a.Login==login).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string owner="Clear_Property",roommates="{\"Clear_Guest\":{}}",furniture="{\"1\":{\"Id\":1}}";
        string login=tag+"_propertyclear",fault=tag+"_propertyclear_fail";
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Clear','PropertyActor',100,'','[]',9)");
        int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters (firstname,lastname,money,SelectedQuest,biz,adminlvl,sim) VALUES ('Clear','Property',500,'','[]',0,-1)");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var acc=NewAccount(login,login+"@example.invalid");acc.Character1=uuid;acc.Redbucks=100;db.Insert(acc);
        int personal=db.InsertWithInt32Identity(new Moneys{Type=1,Holder=owner,Balance=900});
        int reserve1=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=250}),reserve2=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=300});
        int otherReserve=db.InsertWithInt32Identity(new Moneys{Type=2,Holder="",Balance=50});
        int mixedReserve=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=75});
        int id=970000+uuid*3,id2=id+1,otherId=id+2,garage=id+10,garage2=id+11,foreignGarage=id+12,mixedBiz=id+20;
        string h1=id.ToString(),h2=id2.ToString(),h3=otherId.ToString(),charName="char_"+uuid,storage="furniture_"+id+"_1",otherStorage="furniture_"+otherId+"_1";
        int bag=0,unexpected=0,vehicle1=0,vehicle2=0,foreignVehicle=0;var createdItems=new List<int>();
        var asset=new HouseReleaseSnapshot{Id=id,Owner=owner,Uuid=uuid,Login=login,Type=2,Price=10000,BankId=reserve1,BankHolder="",Balance=250,
            Roommates=roommates,GarageId=garage,GarageBaseType=1,GarageUpgrade=2,GarageSlots="{\"0\":123}",Mode=HouseReleaseMode.AdminRevoke};
        var parking=new HouseReleaseSnapshot{Id=id2,Owner=owner,Uuid=uuid,Login=login,Type=7,Price=20000,BankId=reserve2,BankHolder="",Balance=300,
            Roommates="{}",GarageId=garage2,GarageBaseType=1,GarageUpgrade=-1,GarageSlots="{}",Mode=HouseReleaseMode.AdminRevoke};
        var first=new AdminClearHouseSnapshot{Asset=asset,FurniturePresent=true,Furniture=furniture,FurnitureData="legacy",FurnitureAccess="[\"Clear_Guest\"]"};
        var second=new AdminClearHouseSnapshot{Asset=parking,FurniturePresent=false};
        var scope=new AdminClearCoreSnapshot{Uuid=uuid,ActorUuid=actor,ActorRank=9,TargetRank=0,Owner=owner,Login=login,ExpectedCash=500,ExpectedRedbucks=100,
            ExpectedSim=-1,PersonalBank=personal,PersonalBalance=900,OwnerBusinesses="["+mixedBiz+"]",Businesses=new[]{new AdminClearBusinessSnapshot{Id=mixedBiz,Type=0,Price=1000,BankId=mixedReserve,BankHolder="",Balance=75,Products="[]",Orders="[]"}},Houses=new[]{first,second}};
        try
        {
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Bank,personal).Set(c=>c.Biz,scope.OwnerBusinesses).Update();
            var member=new Fracranks{Uuid=uuid,Name=owner,Id=1,Rank=1,Date=now.Date,LastLoginDate=now.Date,Avatar="",Access="[]",@lock="[]",Time="{}",Tasks="[]"};
            var foreignMember=new Fracranks{Uuid=actor,Name="Clear_PropertyActor",Id=1,Rank=2,Date=now.Date,LastLoginDate=now.Date,Avatar="",Access="[]",@lock="[]",Time="{}",Tasks="[]"};
            db.Insert(member);db.Insert(foreignMember);
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Onduty,"police").Update();
            scope.Membership=member;scope.ExpectedOnDuty="police";
            db.Insert(new Businesses{Id=mixedBiz,Owner=owner,Type=0,Sellprice=1000,Money=mixedReserve,Products="[]",Orders="[]",Enterpoint="{}",Unloadpoint="{}"});
            db.Insert(new Garages{Id=garage,Type=1,Position="{}",Rotation="{}",Upgraded=2,CarSlots=asset.GarageSlots});
            db.Insert(new Garages{Id=garage2,Type=1,Position="{}",Rotation="{}",Upgraded=-1,CarSlots="{}"});
            db.Insert(new Houses{Id=h1,Owner=owner,Type=2,Price=10000,Position="{}",Bank=reserve1,Garage=garage,Roommates=roommates,Healkit=1,Alarm=1});
            db.Insert(new Houses{Id=h2,Owner=owner,Type=7,Price=20000,Position="{}",Bank=reserve2,Garage=garage2,Roommates="{}"});
            db.Insert(new Houses{Id=h3,Owner="Unrelated_Owner",Type=2,Price=500,Position="{}",Bank=otherReserve,Garage=0,Roommates="{}"});
            db.Insert(new Furnitures{Uuid=id,Furniture=furniture,Data="legacy",Access=first.FurnitureAccess});
            db.Insert(new Furnitures{Uuid=otherId,Furniture=furniture,Data="other",Access="[]"});
            int Add(string dataId,string location,int slot,int item,string data="")
            {
                int itemId=db.InsertWithInt32Identity(new ItemsData{DataId=dataId,Location=location,SlotId=(short)slot,ItemId=(short)item,ItemCount=1,ItemData=data});
                createdItems.Add(itemId);return itemId;
            }
            int storageItem=Add(storage,"furniture",0,1);
            db.Insert(new Notes{ItemId=storageItem,Name="clear note",Text="clear"});
            int ordinary=Add(charName,"inventory",0,1);
            bag=Add(charName,"accessories",10,-5);
            int bagItem=Add("backpack_"+bag,"backpack",0,1);
            int sim=8100000+uuid%10000;
            int simItem=Add(storage,"furniture",1,271,sim.ToString());
            int plateItem=Add(charName,"inventory",1,272,"CLR42X");
            int otherItem=Add(otherStorage,"furniture",0,1);
            db.Insert(new Notes{ItemId=otherItem,Name="other note",Text="leave"});
            vehicle1=db.InsertWithInt32Identity(new Vehicles{Number="CLRV43A",Holder=owner,Model="adder",Health=100,Fuel=50,Components="{}",Tag=""});
            vehicle2=db.InsertWithInt32Identity(new Vehicles{Number="CLRV43B",Holder=owner,Model="neon",Keynum=7,Health=100,Fuel=50,Components="{}",Tag=""});
            foreignVehicle=db.InsertWithInt32Identity(new Vehicles{Number="CLRV43C",Holder="Unrelated_Owner",Model="neon",Health=100,Fuel=50,Components="{}",Tag=""});
            var v1=new AdminClearVehicleSnapshot{Id=vehicle1,Owner=owner,Number="CLRV43A",Model="adder",KeyNum=0};
            var v2=new AdminClearVehicleSnapshot{Id=vehicle2,Owner=owner,Number="CLRV43B",Model="neon",KeyNum=7};
            scope.Vehicles=new[]{v1,v2};
            string slots="{\"0\":"+vehicle1+",\"1\":"+foreignVehicle+"}";
            db.Insert(new Garages{Id=foreignGarage,Type=1,Upgraded=2,Position="{}",Rotation="{}",CarSlots=slots});
            var garageScope=new AdminClearGarageSnapshot{Id=foreignGarage,BaseType=1,Upgrade=2,Slots=slots};
            scope.ExternalGarages=new[]{garageScope};
            int trunkBag=Add("vehicle_"+vehicle1,"vehicle",0,-5);
            int trunkBagItem=Add("backpack_"+trunkBag,"backpack",0,1);
            int trunkItem=Add("vehicle_"+vehicle2,"vehicle",0,1);
            int foreignTrunk=Add("vehicle_"+foreignVehicle,"vehicle",0,1);
            var inventory=AdminClearInventoryStore.ReadScope(db,uuid,scope.Houses,scope.Vehicles);
            scope.Items=inventory.Rows;
            bool Unchanged()=>db.Houses.Single(h=>h.Id==h1).Owner==owner&&db.Houses.Single(h=>h.Id==h2).Owner==owner&&
                db.Houses.Single(h=>h.Id==h1).Roommates==roommates&&db.Furniture.Single(f=>f.Uuid==id).Furniture==furniture&&
                db.Garages.Single(g=>g.Id==garage).Upgraded==2&&db.Money.Single(m=>m.Id==reserve1).Balance==250&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==500&&db.ItemsData.Count(i=>createdItems.Contains(i.AutoId))==createdItems.Count&&
                db.Notes.Any(n=>n.ItemId==storageItem)&&db.Fracranks.Count(r=>r.Uuid==uuid)==1&&db.Characters.Single(c=>c.Uuid==uuid).Onduty=="police"&&db.Vehicles.Count(v=>v.AutoId==vehicle1||v.AutoId==vehicle2)==2&&db.Garages.Single(g=>g.Id==foreignGarage).CarSlots==slots&&db.Accounts.Single(a=>a.Login==login).Redbucks==100&&
                db.Businesses.Single(x=>x.Id==mixedBiz).Owner==owner&&db.Money.Single(m=>m.Id==mixedReserve).Balance==75&&db.Characters.Single(c=>c.Uuid==uuid).Biz==scope.OwnerBusinesses;
            Check(inventory.Rows.Length==9&&inventory.Locations.Contains("backpack_"+trunkBag)&&!inventory.Locations.Contains("vehicle_"+foreignVehicle)&&inventory.Locations.Contains("backpack_"+bag)&&!inventory.Locations.Contains(otherStorage),"bulk reset scopes exact personal, nested backpack and owned furniture storage only");
            scope.Membership=null;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects omitted faction member");scope.Membership=member;
            member.Name="Wrong_Name";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects mismatched member name");member.Name=owner;
            member.Rank=2;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale member rank");member.Rank=1;
            member.Access="[42]";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale membership permissions");member.Access="[]";
            scope.ExpectedOnDuty="stale";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale on-duty state");scope.ExpectedOnDuty="police";
            scope.Membership=foreignMember;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects foreign membership");scope.Membership=member;
            db.Characters.Where(r=>r.Uuid==uuid).Set(r=>r.Fraction,2).Set(r=>r.Fractionlvl,1).Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects conflicting legacy faction flags");
            db.Characters.Where(r=>r.Uuid==uuid).Set(r=>r.Fraction,0).Set(r=>r.Fractionlvl,0).Update();
            db.Insert(member);
            try{Check(AdminClearCoreStore.Clear(db,scope)==null&&db.Fracranks.Count(r=>r.Uuid==uuid)==2,"bulk reset rejects duplicate exact faction rows");}
            finally{db.Fracranks.Where(r=>r.Uuid==uuid).Delete();db.Insert(member);}
            db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Name,owner.ToLowerInvariant()).Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects foreign UUID claiming same name");
            db.Fracranks.Where(r=>r.Uuid==actor).Set(r=>r.Name,foreignMember.Name).Update();
            int leader=db.Fractionranks.Where(r=>r.Fraction==1).Max(r=>r.Rank).Value;
            db.Fracranks.Where(r=>r.Uuid==uuid).Set(r=>r.Rank,leader).Update();member.Rank=leader;
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset refuses unresolved faction leadership");
            db.Fracranks.Where(r=>r.Uuid==uuid).Set(r=>r.Rank,1).Update();member.Rank=1;

            scope.Vehicles=new[]{v1};Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects omitted owned vehicle");scope.Vehicles=new[]{v1,v2};
            v2.KeyNum=6;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale vehicle key generation");v2.KeyNum=7;
            v2.Number="CLRV43C";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects wrong plate identity");v2.Number="CLRV43B";
            v2.Owner="Unrelated_Owner";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects foreign owner snapshot");v2.Owner=owner;
            db.Vehicles.Where(v=>v.AutoId==foreignVehicle).Set(v=>v.Number,"clrv43a").Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects duplicate canonical installed plate");
            db.Vehicles.Where(v=>v.AutoId==foreignVehicle).Set(v=>v.Number,"CLRV43C").Update();
            db.Vehicles.Where(v=>v.AutoId==foreignVehicle).Set(v=>v.Number,vehicle1.ToString()).Update();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects SQL-id trunk aliased by foreign numeric plate");
            db.Vehicles.Where(v=>v.AutoId==foreignVehicle).Set(v=>v.Number,"CLRV43C").Update();
            scope.Items=scope.Items.Where(r=>r.AutoId!=trunkBagItem).ToArray();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects missing nested trunk bag item");scope.Items=inventory.Rows;
            scope.Items=scope.Items.Append(db.ItemsData.Single(r=>r.AutoId==foreignTrunk)).ToArray();
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects foreign trunk item");scope.Items=inventory.Rows;
            scope.ExternalGarages=Array.Empty<AdminClearGarageSnapshot>();Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects omitted external garage");scope.ExternalGarages=new[]{garageScope};
            garageScope.Slots="{}";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale external slots");garageScope.Slots=slots;
            int alias=Add("VEHICLE_ clrv43a ","vehicle",0,1);
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset refuses ambiguous legacy plate trunk");
            db.ItemsData.Where(r=>r.AutoId==alias).Delete();createdItems.Remove(alias);
            int plateAlias=Add(otherStorage,"furniture",2,272,"clrv43a");
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset refuses installed and physical plate collision");
            db.ItemsData.Where(r=>r.AutoId==plateAlias).Delete();createdItems.Remove(plateAlias);
            var vehicleLot=db.InsertWithInt32Identity(new Auctions{Type=2,ElementId=vehicle2,CreateUUID=actor,Title="vehicle clear conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            try{Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"active auction on exact vehicle blocks reset");}
            finally{db.Auctions.Where(r=>r.AutoId==vehicleLot).Delete();}
            scope.Houses=new[]{first};Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects omitted parking");scope.Houses=new[]{first,second};
            asset.Roommates="{}";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale roommates");asset.Roommates=roommates;
            asset.GarageUpgrade=1;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale garage state");asset.GarageUpgrade=2;
            db.Houses.Where(h=>h.Id==h2).Set(h=>h.Garage,garage).Update();parking.GarageId=garage;
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects shared garage");
            db.Houses.Where(h=>h.Id==h2).Set(h=>h.Garage,garage2).Update();parking.GarageId=garage2;
            db.Houses.Where(h=>h.Id==h2).Set(h=>h.Bank,reserve1).Update();parking.BankId=reserve1;parking.Balance=250;
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects shared home reserve");
            db.Houses.Where(h=>h.Id==h2).Set(h=>h.Bank,reserve2).Update();parking.BankId=reserve2;parking.Balance=300;

            first.Furniture="{}";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale furniture dictionary");first.Furniture=furniture;
            first.FurnitureAccess="[]";Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale furniture access snapshot");first.FurnitureAccess="[\"Clear_Guest\"]";
            db.Insert(new Furnitures{Uuid=id,Furniture="{}",Data="duplicate",Access="[]"});
            try
            {
                Check(AdminClearCoreStore.Clear(db,scope)==null&&db.Furniture.Count(f=>f.Uuid==id)==2&&db.Houses.Single(h=>h.Id==h1).Owner==owner,
                    "duplicate furniture source blocks bulk reset");
            }
            finally{db.Furniture.Where(f=>f.Uuid==id&&f.Data=="duplicate").Delete();}
            var houseLot=db.InsertWithInt32Identity(new Auctions{Type=0,ElementId=id,CreateUUID=actor,Title="house clear conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            try{Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"active auction on exact house blocks reset even if seller cache differs");}
            finally{db.Auctions.Where(r=>r.AutoId==houseLot).Delete();}

            parking.Price=19999;Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects stale second house");parking.Price=20000;
            scope.Items=scope.Items.Where(r=>r.AutoId!=bagItem).ToArray();Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects omitted backpack item");scope.Items=inventory.Rows;
            scope.Items=scope.Items.Append(db.ItemsData.Single(r=>r.AutoId==otherItem)).ToArray();Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset rejects unrelated furniture item");scope.Items=inventory.Rows;
            unexpected=Add("furniture_"+id+"_999","furniture",0,1);
            Check(AdminClearInventoryStore.ReadScope(db,uuid,scope.Houses)==null&&AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"unknown furniture storage blocks entire reset");
            db.ItemsData.Where(r=>r.AutoId==unexpected).Delete();createdItems.Remove(unexpected);
            var activeTrade=tag+"_trade";db.Insert(new InventoryTradeRow{Id=activeTrade,First=uuid,Second=actor,State=0});
            try{Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"active trade blocks confiscation");}
            finally{db.GetTable<InventoryTradeRow>().Where(r=>r.Id==activeTrade).Delete();}
            var duplicate=Add(otherStorage,"furniture",2,271,sim.ToString());
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset refuses duplicated physical SIM");
            db.ItemsData.Where(r=>r.AutoId==duplicate).Delete();createdItems.Remove(duplicate);
            int duplicatePlate=Add(otherStorage,"furniture",2,272,"clr42x");
            Check(AdminClearCoreStore.Clear(db,scope)==null&&Unchanged(),"bulk reset refuses case-insensitive duplicate physical plate");
            db.ItemsData.Where(r=>r.AutoId==duplicatePlate).Delete();createdItems.Remove(duplicatePlate);

            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON accounts FOR EACH ROW BEGIN IF OLD.login='{login}' AND NEW.redbucks<>OLD.redbucks THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced final house clear failure'; END IF; END");
            try
            {
                bool resetFailed=false;try{AdminClearCoreStore.Clear(db,scope);}catch(Exception){resetFailed=true;}
                Check(resetFailed&&Unchanged(),"final failure restores houses, garage, furniture, items, notes and balances");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return AdminClearCoreStore.Clear(conn,scope);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=race.Single(x=>x!=null);
            Check(done.RemovedFraction==1&&!db.Fracranks.Any(r=>r.Uuid==uuid)&&db.Fracranks.Single(r=>r.Uuid==actor).Rank==2&&db.Characters.Single(c=>c.Uuid==uuid).Onduty==""&&done.ReleasedBusinesses.SequenceEqual(new[]{mixedBiz})&&db.Businesses.Single(x=>x.Id==mixedBiz).Owner=="Государство"&&db.Money.Single(m=>m.Id==mixedReserve).Balance==0&&
                db.Characters.Single(c=>c.Uuid==uuid).Biz=="[]"&&done.ReleasedHouses.SequenceEqual(new[]{id,id2})&&done.DeletedItems.Length==9&&done.DeletedVehicles.SequenceEqual(new[]{vehicle1,vehicle2}.OrderBy(x=>x))&&db.Vehicles.Count(v=>v.AutoId==vehicle1||v.AutoId==vehicle2)==0&&db.Vehicles.Any(v=>v.AutoId==foreignVehicle)&&db.Garages.Single(g=>g.Id==foreignGarage).CarSlots=="{\"1\":"+foreignVehicle+"}"&&db.Garages.Single(g=>g.Id==foreignGarage).Upgraded==2&&db.ItemsData.Any(i=>i.AutoId==foreignTrunk)&&done.ReleasedItemSims.SequenceEqual(new[]{sim})&&done.ReleasedPlates.SequenceEqual(new[]{"CLR42X","CLRV43A","CLRV43B"})&&
                db.Houses.Single(h=>h.Id==h1).Owner==""&&db.Houses.Single(h=>h.Id==h2).Owner==""&&db.Houses.Single(h=>h.Id==h1).Roommates=="{}"&&
                db.Houses.Single(h=>h.Id==h1).Alarm==0&&db.Houses.Single(h=>h.Id==h1).Healkit==0&&db.Furniture.Single(f=>f.Uuid==id).Furniture=="{}"&&
                db.Furniture.Single(f=>f.Uuid==id).Access=="[]"&&db.Furniture.Single(f=>f.Uuid==id).Data=="legacy"&&db.Garages.Single(g=>g.Id==garage).Upgraded==-1&&
                db.Garages.Single(g=>g.Id==garage).CarSlots=="{}"&&db.Money.Single(m=>m.Id==reserve1).Balance==0&&db.Money.Single(m=>m.Id==reserve2).Balance==0&&
                db.ItemsData.Count(r=>createdItems.Contains(r.AutoId))==2&&db.ItemsData.Any(r=>r.AutoId==otherItem)&&!db.Notes.Any(n=>n.ItemId==storageItem)&&
                db.Notes.Any(n=>n.ItemId==otherItem)&&db.Houses.Single(h=>h.Id==h3).Owner=="Unrelated_Owner"&&db.Furniture.Single(f=>f.Uuid==otherId).Furniture==furniture&&
                db.Money.Single(m=>m.Id==otherReserve).Balance==50&&db.Characters.Single(c=>c.Uuid==uuid).Money==0&&!db.GetTable<PayoutRow>().Any(r=>r.Uuid==uuid),
                "bulk clear atomically removes both properties, furniture, exact personal and storage items without payout or unrelated changes");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Notes.Where(n=>createdItems.Contains(n.ItemId)).Delete();db.ItemsData.Where(r=>createdItems.Contains(r.AutoId)).Delete();
            db.Furniture.Where(f=>f.Uuid==id||f.Uuid==otherId).Delete();db.Houses.Where(h=>h.Id==h1||h.Id==h2||h.Id==h3).Delete();
            db.Garages.Where(g=>g.Id==garage||g.Id==garage2||g.Id==foreignGarage).Delete();db.Vehicles.Where(v=>v.AutoId==vehicle1||v.AutoId==vehicle2||v.AutoId==foreignVehicle).Delete();db.Businesses.Where(x=>x.Id==mixedBiz).Delete();db.Money.Where(m=>m.Id==personal||m.Id==reserve1||m.Id==reserve2||m.Id==otherReserve||m.Id==mixedReserve).Delete();
            db.Fracranks.Where(c=>c.Uuid==uuid||c.Uuid==actor).Delete();db.Characters.Where(c=>c.Uuid==uuid||c.Uuid==actor).Delete();db.Accounts.Where(a=>a.Login==login).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const int faction=994001,otherFaction=994002;
        const string firstName="Faction_First",secondName="Faction_Second",thirdName="Faction_Third";
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl,onduty) VALUES ('Faction','First',10,'','[]',0,'duty')");
        int first=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl,onduty) VALUES ('Faction','Second',20,'','[]',0,'duty')");
        int second=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl,onduty) VALUES ('Faction','Third',30,'','[]',0,'duty')");
        int third=db.Execute<int>("SELECT LAST_INSERT_ID()");
        Fracranks Member(int uuid,string name,int id,int rank=1)=>new Fracranks{Uuid=uuid,Name=name,Id=id,Rank=rank,Date=now.Date,LastLoginDate=now.Date,
            Avatar="",Access="[]",@lock="[]",Time="{}",Tasks="[]"};
        var firstMember=Member(first,firstName,faction);
        var secondMember=Member(second,secondName,faction);
        var thirdMember=Member(third,thirdName,otherFaction);
        string fail=tag+"_frac_fail";
        try
        {
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");
                try{return FractionMembershipStore.Add(conn,firstMember);}catch(MySqlConnector.MySqlException){return false;}catch(MySql.Data.MySqlClient.MySqlException){return false;}
            })));
            Check(race.Count(x=>x)==1&&db.Fracranks.Count(r=>r.Uuid==first)==1&&db.Characters.Single(r=>r.Uuid==first).Onduty=="","faction admission serializes competing inserts and clears duty");
            Check(!FractionMembershipStore.Add(db,Member(first,firstName,otherFaction)),"faction admission rejects second membership");
            Check(!FractionMembershipStore.Add(db,Member(second,firstName,faction)),"faction admission rejects foreign character name");
            Check(FractionMembershipStore.Add(db,secondMember)&&FractionMembershipStore.Add(db,thirdMember),"independent legitimate faction members inserted");
            var newer=Member(first,firstName,faction,2);newer.Score=19;newer.Access="[5]";
            Check(FractionMembershipStore.Save(db,firstMember,newer)&&db.Fracranks.Single(r=>r.Uuid==first).Score==19,"exact member save persists ranking and permissions");
            Check(!FractionMembershipStore.Save(db,firstMember,firstMember)&&!FractionMembershipStore.Remove(db,firstMember),"stale member snapshot cannot overwrite or remove newer membership");
            db.Insert(newer);
            try{Check(!FractionMembershipStore.Save(db,newer,newer)&&db.Fracranks.Count(r=>r.Uuid==first)==2,"duplicate membership blocks ordinary save");}
            finally{db.Fracranks.Where(r=>r.Uuid==first).Delete();db.Insert(newer);}
            Check(!FractionMembershipStore.ClearFaction(db,faction,new[]{newer})&&db.Fracranks.Count(r=>r.Id==faction)==2,"whole faction clear rejects incomplete roster");
            db.Characters.Where(r=>r.Uuid==second).Set(r=>r.Onduty,"duty").Update();
            db.Execute($"CREATE TRIGGER {fail} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={second} AND OLD.onduty<>NEW.onduty THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced faction clear failure'; END IF; END");
            try
            {
                bool error=false;try{FractionMembershipStore.ClearFaction(db,faction,new[]{newer,secondMember});}catch(Exception){error=true;}
                Check(error&&db.Fracranks.Count(r=>r.Id==faction)==2&&db.Characters.Single(r=>r.Uuid==second).Onduty=="duty","whole faction clear rolls every member back on late failure");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            Check(FractionMembershipStore.ClearFaction(db,faction,new[]{newer,secondMember})&&!db.Fracranks.Any(r=>r.Id==faction)&&FractionMembershipStore.Same(db.Fracranks.Single(r=>r.Uuid==third),thirdMember),"whole faction clear preserves unrelated faction");
            Check(!FractionMembershipStore.Save(db,newer,newer)&&!FractionMembershipStore.Remove(db,newer),"retired member cannot be saved or removed again");
            db.Characters.Where(r=>r.Uuid==first).Set(r=>r.Fraction,faction).Set(r=>r.Fractionlvl,1).Update();
            db.Execute($"CREATE TRIGGER {fail} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={first} AND OLD.fraction<>NEW.fraction THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced migration failure'; END IF; END");
            try
            {
                bool error=false;try{FractionMembershipStore.MigrateLegacy(db,first,firstName,faction,1,now.Date);}catch(Exception){error=true;}
                Check(error&&!db.Fracranks.Any(r=>r.Uuid==first)&&db.Characters.Single(r=>r.Uuid==first).Fraction==faction,"legacy migration rolls back insert and retains old flags on failure");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fail}");}
            Check(FractionMembershipStore.MigrateLegacy(db,first,firstName,faction,1,now.Date)&&db.Fracranks.Single(r=>r.Uuid==first).Name==firstName&&db.Characters.Single(r=>r.Uuid==first).Fraction==0,"legacy migration persists full name and clears exact flags atomically");
            Check(!FractionMembershipStore.MigrateLegacy(db,first,firstName,faction,1,now.Date)&&db.Fracranks.Count(r=>r.Uuid==first)==1,"legacy migration cannot duplicate on replay");
            db.Characters.Where(r=>r.Uuid==third).Set(r=>r.Fraction,faction).Set(r=>r.Fractionlvl,1).Update();
            Check(!FractionMembershipStore.MigrateLegacy(db,third,thirdName,faction,1,now.Date)&&FractionMembershipStore.Same(db.Fracranks.Single(r=>r.Uuid==third),thirdMember)&&db.Characters.Single(r=>r.Uuid==third).Fraction==faction,"legacy migration refuses conflicting current membership");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fail}");
            db.Fracranks.Where(r=>r.Uuid==first||r.Uuid==second||r.Uuid==third).Delete();
            db.Characters.Where(r=>r.Uuid==first||r.Uuid==second||r.Uuid==third).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string sellerName="Car_Seller",buyerName="Car_Buyer";
        string sellerLogin=tag+"_car_seller",buyerLogin=tag+"_car_buyer",fault=tag+"_car_sale_fail";
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Car','Seller',100,'','[]',0)");
        int saleSeller=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Car','Buyer',1000,'','[]',0)");
        int saleBuyer=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var sa=NewAccount(sellerLogin,sellerLogin+"@example.invalid");sa.Character1=saleSeller;db.Insert(sa);
        var ba=NewAccount(buyerLogin,buyerLogin+"@example.invalid");ba.Character1=saleBuyer;db.Insert(ba);
        int saleVehicle=db.InsertWithInt32Identity(new Vehicles{Number="SALE45",Holder=sellerName,Model="adder",Keynum=4,Health=100,Fuel=50,Components="{}",Tag=""});
        int foreignVehicle=db.InsertWithInt32Identity(new Vehicles{Number="OTHER45",Holder=buyerName,Model="neon",Health=100,Fuel=50,Components="{}",Tag=""});
        int garage=985000+saleBuyer,oldGarage=garage+1;
        string homeId=(garage+100).ToString(),oldSlots="{\"0\":"+saleVehicle+",\"1\":"+foreignVehicle+"}",targetSlots="{\"1\":"+foreignVehicle+"}";
        int trunk=0,oldKey=0,ticket=0,saleLot=0;
        var financeToken=Guid.NewGuid();
        var scope=new VehicleSaleSnapshot{Seller=saleSeller,Buyer=saleBuyer,SellerName=sellerName,BuyerName=buyerName,SellerLogin=sellerLogin,BuyerLogin=buyerLogin,Price=300,
            Vehicle=new AdminClearVehicleSnapshot{Id=saleVehicle,Owner=sellerName,Number="SALE45",Model="adder",KeyNum=4},
            BuyerHouse=homeId,BuyerHouses=new[]{homeId},BuyerGarage=new AdminClearGarageSnapshot{Id=garage,BaseType=1,Upgrade=-1,Slots=targetSlots},MaxCars=3,
            ReferencedGarages=new[]{new AdminClearGarageSnapshot{Id=oldGarage,BaseType=1,Upgrade=-1,Slots=oldSlots}}};
        var intents=new VehicleSaleIntentStore();var sellerSession=new object();var buyerSession=new object();var carRef=new object();
        var offer=intents.Issue(scope,sellerSession,buyerSession,carRef,5,now);
        Check(offer!=null&&intents.Take(saleSeller,offer.Token,now)==null&&intents.Take(saleBuyer,Guid.NewGuid(),now)==null,"vehicle sale exact token belongs only to saleBuyer");
        Check(offer.Matches(sellerSession,buyerSession,carRef,5)&&!offer.Matches(new object(),buyerSession,carRef,5)&&!offer.Matches(sellerSession,buyerSession,carRef,6),"vehicle sale binds sessions, asset and ownership generation");
        Check(intents.Issue(scope,sellerSession,buyerSession,carRef,5,now)==null,"vehicle sale does not overwrite live offer");
        Check(intents.Take(saleBuyer,offer.Token,now)==offer&&intents.Take(saleBuyer,offer.Token,now)==null,"vehicle sale confirmation single use");
        offer=intents.Issue(scope,sellerSession,buyerSession,carRef,5,now);
        Check(intents.Take(saleBuyer,offer.Token,now.AddMinutes(2))==null,"vehicle sale quote expires");
        try
        {
            db.Insert(new Garages{Id=garage,Type=1,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=targetSlots});
            db.Insert(new Garages{Id=oldGarage,Type=1,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=oldSlots});
            db.Insert(new Houses{Id=homeId,Owner=buyerName,Type=2,Price=100,Position="{}",Garage=garage,Roommates="{}"});
            trunk=db.InsertWithInt32Identity(new ItemsData{DataId="vehicle_"+saleVehicle,Location="vehicle",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});
            oldKey=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+saleSeller,Location="inventory",SlotId=0,ItemId=19,ItemCount=1,ItemData=saleVehicle+"_4"});
            bool Unchanged()=>db.Vehicles.Single(v=>v.AutoId==saleVehicle).Holder==sellerName&&db.Vehicles.Single(v=>v.AutoId==saleVehicle).Keynum==4&&
                db.Characters.Single(c=>c.Uuid==saleSeller).Money==100&&db.Characters.Single(c=>c.Uuid==saleBuyer).Money==1000&&
                db.Garages.Single(g=>g.Id==oldGarage).CarSlots==oldSlots&&db.Garages.Single(g=>g.Id==garage).CarSlots==targetSlots&&
                !db.ItemsData.Any(i=>i.DataId=="warehouse_"+saleBuyer)&&db.ItemsData.Any(i=>i.AutoId==trunk)&&db.ItemsData.Any(i=>i.AutoId==oldKey);
            int Captured()=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE source='vehicle-private-sale' AND (actor=@buyer OR actor=@seller)",new DataParameter("buyer",saleBuyer),new DataParameter("seller",saleSeller));
            VehicleSaleResult Buy(int buyerCash=1000,int sellerCash=100)=>VehicleSaleStore.Buy(db,scope,buyerCash,sellerCash,Array.Empty<int>(),_=>false,financeToken,FinanceLedgerStore.AppendPrivateVehicleSale);
            Check(VehicleSaleStore.Buy(db,scope,1000,100,Array.Empty<int>(),_=>false,Guid.Empty,FinanceLedgerStore.AppendPrivateVehicleSale)==null&&Unchanged()&&Captured()==0,"vehicle sale requires actual operation token");
            Check(VehicleSaleStore.Buy(db,scope,1000,100,Array.Empty<int>(),_=>false,financeToken,null)==null&&Unchanged()&&Captured()==0,"vehicle sale requires scoped finance capture");
            scope.BuyerLogin=sellerLogin;Check(Buy()==null&&Unchanged(),"vehicle sale rejects foreign or same account");scope.BuyerLogin=buyerLogin;
            scope.Price=0;Check(Buy()==null&&Unchanged(),"vehicle sale rejects nonpositive price");scope.Price=300;
            Check(Buy(999)==null&&Buy(299)==null&&Unchanged(),"vehicle sale rejects stale or insufficient cash");
            scope.Vehicle.Number="OTHER45";Check(Buy()==null&&Unchanged(),"vehicle sale rejects wrong plate");scope.Vehicle.Number="SALE45";
            scope.Vehicle.KeyNum=3;Check(Buy()==null&&Unchanged(),"vehicle sale rejects stale key generation");scope.Vehicle.KeyNum=4;
            scope.BuyerHouses=Array.Empty<string>();Check(Buy()==null&&Unchanged(),"vehicle sale rejects omitted buyer home");scope.BuyerHouses=new[]{homeId};
            scope.Vehicle.Model="neon";Check(Buy()==null&&Unchanged(),"vehicle sale rejects stale vehicle model");scope.Vehicle.Model="adder";
            var activeTrade=tag+"_car_trade";
            db.Insert(new InventoryTradeRow{Id=activeTrade,First=saleSeller,Second=saleBuyer,State=0});
            try{Check(Buy()==null&&Unchanged(),"vehicle sale refuses competing open inventory trade");}
            finally{db.GetTable<InventoryTradeRow>().Where(r=>r.Id==activeTrade).Delete();}
            int duplicatePlate=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+saleSeller,Location="inventory",SlotId=3,ItemId=272,ItemCount=1,ItemData="sale45"});
            Check(Buy()==null&&Unchanged(),"vehicle sale refuses duplicate physical plate");db.ItemsData.Where(i=>i.AutoId==duplicatePlate).Delete();
            int aliasTrunk=db.InsertWithInt32Identity(new ItemsData{DataId="vehicle_SALE45",Location="vehicle",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});
            Check(Buy()==null&&Unchanged(),"vehicle sale refuses ambiguous legacy trunk");db.ItemsData.Where(i=>i.AutoId==aliasTrunk).Delete();
            scope.MaxCars=1;Check(Buy()==null&&Unchanged(),"vehicle sale rejects buyer capacity");scope.MaxCars=3;
            var refs=scope.ReferencedGarages;scope.ReferencedGarages=Array.Empty<AdminClearGarageSnapshot>();Check(Buy()==null&&Unchanged(),"vehicle sale rejects omitted source garage");scope.ReferencedGarages=refs;
            scope.BuyerGarage.Slots="{}";Check(Buy()==null&&Unchanged(),"vehicle sale refuses stale buyer garage");scope.BuyerGarage.Slots=targetSlots;
            ticket=db.InsertWithInt32Identity(new Vehicletickets{VehAutoId=saleVehicle,VehNumber="SALE45",Model="adder",HolderAutoId=saleSeller,HolderName=sellerName,PolicAutoId=saleBuyer,PolicName=buyerName,Text="",Link="",Time=now,Price=100,IsEvac=true});
            Check(Buy()==null&&Unchanged(),"vehicle sale refuses impounded car");db.Vehicleticket.Where(t=>t.AutoId==ticket).Delete();
            saleLot=db.InsertWithInt32Identity(new Auctions{Type=2,ElementId=saleVehicle,CreateUUID=saleSeller,Title="sale conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            Check(Buy()==null&&Unchanged(),"vehicle sale refuses active auction");db.Auctions.Where(t=>t.AutoId==saleLot).Delete();
            int badKey=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+saleSeller,Location="inventory",SlotId=1,ItemId=19,ItemCount=1,ItemData=saleVehicle+"_5"});
            Check(Buy()==null&&Unchanged(),"vehicle sale refuses preexisting future key generation");db.ItemsData.Where(i=>i.AutoId==badKey).Delete();
            db.Characters.Where(c=>c.Uuid==saleSeller).Set(c=>c.Money,int.MaxValue-100).Update();
            Check(Buy(1000,int.MaxValue-100)==null&&db.Vehicles.Single(v=>v.AutoId==saleVehicle).Holder==sellerName,"vehicle sale rejects overflow");db.Characters.Where(c=>c.Uuid==saleSeller).Set(c=>c.Money,100).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={saleSeller} AND OLD.money<>NEW.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller credit failure'; END IF; END");
            try{bool saleFailed=false;try{Buy();}catch(Exception){saleFailed=true;}Check(saleFailed&&Unchanged(),"vehicle sale rolls back key, ownership, slots and buyer debit on seller credit failure");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            Check(Captured()==0,"rejected vehicle sales never record finance events");
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={saleSeller} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller ledger failure'; END IF; END");
            try{bool saleFailed=false;try{Buy();}catch(Exception){saleFailed=true;}Check(saleFailed&&Unchanged()&&Captured()==0,"vehicle sale rolls back the buyer ledger, both wallets, ownership, slots and key on second ledger failure");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");try{return VehicleSaleStore.Buy(conn,scope,1000,100,Array.Empty<int>(),_=>false,financeToken,FinanceLedgerStore.AppendPrivateVehicleSale);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=race.Single(x=>x!=null);
            Check(done.Key.ItemData==saleVehicle+"_5"&&db.Vehicles.Single(v=>v.AutoId==saleVehicle).Holder==buyerName&&db.Vehicles.Single(v=>v.AutoId==saleVehicle).Keynum==5&&
                db.Characters.Single(c=>c.Uuid==saleSeller).Money==400&&db.Characters.Single(c=>c.Uuid==saleBuyer).Money==700&&
                db.Garages.Single(g=>g.Id==oldGarage).CarSlots==targetSlots&&done.Garages[garage][0]==saleVehicle&&
                db.ItemsData.Any(i=>i.AutoId==oldKey)&&db.ItemsData.Any(i=>i.AutoId==trunk)&&db.ItemsData.Count(i=>i.DataId=="warehouse_"+saleBuyer)==1,
                "vehicle sale commits exact wallets, new key, ownership and garage slots once; preserves trunk and old inert key");
            int LedgerDelta(int id)=>db.Execute<int>("SELECT delta FROM regal_finance_events WHERE actor=@actor AND source='vehicle-private-sale' AND operation_id=@token",new DataParameter("actor",id),new DataParameter("token",financeToken.ToString("N")));
            Check(Captured()==2&&LedgerDelta(saleBuyer)==-300&&LedgerDelta(saleSeller)==300,"race winner records exact gross seller proceeds and buyer acquisition cost under the original token");
            Check(Buy()==null&&db.ItemsData.Count(i=>i.DataId=="warehouse_"+saleBuyer)==1&&Captured()==2,"old sale replay cannot mint second key or duplicate finance events");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");
            db.Execute("DELETE FROM regal_finance_events WHERE source='vehicle-private-sale' AND (actor=@buyer OR actor=@seller)",new DataParameter("buyer",saleBuyer),new DataParameter("seller",saleSeller));
            db.Auctions.Where(t=>t.AutoId==saleLot).Delete();db.Vehicleticket.Where(t=>t.AutoId==ticket).Delete();
            db.ItemsData.Where(i=>i.AutoId==trunk||i.AutoId==oldKey||i.DataId=="warehouse_"+saleBuyer||i.DataId=="char_"+saleSeller).Delete();
            db.Houses.Where(h=>h.Id==homeId).Delete();db.Garages.Where(g=>g.Id==garage||g.Id==oldGarage).Delete();
            db.Vehicles.Where(v=>v.AutoId==saleVehicle||v.AutoId==foreignVehicle).Delete();
            db.Characters.Where(c=>c.Uuid==saleBuyer||c.Uuid==saleSeller).Delete();db.Accounts.Where(a=>a.Login==buyerLogin||a.Login==sellerLogin).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string owner="Gov_Car";
        string login=tag+"_gov_car",fault=tag+"_gov_car_fail";
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz) VALUES ('Gov','Car',100,'','[]')");
        int uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var user=NewAccount(login,login+"@example.invalid");user.Character1=uuid;user.Viplvl=3;db.Insert(user);
        var priorSlots=db.Garages.ToList().Select(g=>AdminClearVehicleStore.ParseSlots(g.CarSlots)).ToArray();
        Check(priorSlots.All(slots=>slots!=null),"gov vehicle fixture has valid existing garages");
        int nextAuto=db.Execute<int>("SELECT AUTO_INCREMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='vehicles'");
        int car=Math.Max(nextAuto,checked(db.Vehicles.Select(v=>v.AutoId).ToList().Concat(priorSlots.SelectMany(slots=>slots.Values)).DefaultIfEmpty(0).Max()+1));
        int other=checked(car+1);
        // Explicit identities cannot collide with dangling saved slot IDs or depend on concurrent test inserts.
        db.Execute("INSERT INTO vehicles(auto_id,number,holder,model,keynum,health,fuel,components,tag) VALUES (@id,'GOVCAR01','Gov_Car','adder',4,100,50,'{}','')",new DataParameter("id",car));
        db.Execute("INSERT INTO vehicles(auto_id,number,holder,model,keynum,health,fuel,components,tag) VALUES (@id,'GOVCAR02','Other_Car','neon',0,100,50,'{}','')",new DataParameter("id",other));
        int firstGarage=970000+uuid,secondGarage=firstGarage+1,thirdGarage=firstGarage+2;
        string original="{\"0\":"+car+",\"1\":"+other+"}",otherOnly="{\"1\":"+other+"}";
        db.Insert(new Garages{Id=firstGarage,Type=1,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=original});
        db.Insert(new Garages{Id=secondGarage,Type=1,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=original});
        db.Insert(new Garages{Id=thirdGarage,Type=1,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=otherOnly});
        var token=Guid.NewGuid();
        var scope=new VehicleGovSaleSnapshot{Uuid=uuid,Login=login,Vehicle=new AdminClearVehicleSnapshot{Id=car,Number="GOVCAR01",Model="adder",Owner=owner,KeyNum=4},
            MarketPrice=1000,Vip=3,Amount=500,ReferencedGarages=new[]{
                new AdminClearGarageSnapshot{Id=firstGarage,BaseType=1,Upgrade=-1,Slots=original},
                new AdminClearGarageSnapshot{Id=secondGarage,BaseType=1,Upgrade=-1,Slots=original}}};
        string source=VehicleGovSaleStore.Source(car,token),trade=Guid.NewGuid().ToString("N");
        bool Unchanged()=>db.Vehicles.Any(v=>v.AutoId==car&&v.Holder==owner)&&db.Garages.Single(g=>g.Id==firstGarage).CarSlots==original&&
            db.Garages.Single(g=>g.Id==secondGarage).CarSlots==original&&!db.GetTable<PayoutRow>().Any(r=>r.Source==source)&&db.Characters.Single(c=>c.Uuid==uuid).Money==100;
        VehicleGovSaleResult Sell()=>VehicleGovSaleStore.Release(db,scope,token);
        try
        {
            foreach(var pair in new[]{(0,400),(1,400),(2,400),(3,500),(4,600),(5,600)})
                Check(VehicleGovSaleStore.Compensation(1000,pair.Item1)==pair.Item2,"gov vehicle VIP tariff "+pair.Item1);
            Check(VehicleGovSaleStore.Compensation(0,3)==0&&VehicleGovSaleStore.Compensation(1000,9)==0,"gov vehicle rejects invalid tariff");
            var intents=new VehicleGovSaleIntentStore();var acct=new object();var character=new object();var session=new object();var asset=new object();
            var intent=intents.Issue(scope,acct,character,session,asset,5,now);
            Check(intent!=null&&intents.Take(uuid,intent.Token,acct,character,new object(),now)==null&&intents.Take(uuid,Guid.NewGuid(),acct,character,session,now)==null,"gov vehicle token cannot clear another exact actor");
            Check(intent.Matches(scope,acct,character,session,asset,5,now)&&!intent.Matches(scope,acct,character,session,asset,6,now),"gov vehicle token binds ownership epoch");
            scope.MarketPrice=2000;Check(!intent.Matches(scope,acct,character,session,asset,5,now),"gov vehicle quote market change invalidates");scope.MarketPrice=1000;
            Check(intents.Take(uuid,intent.Token,acct,character,session,now)==intent&&intents.Take(uuid,intent.Token,acct,character,session,now)==null,"gov vehicle token single use");
            intent=intents.Issue(scope,acct,character,session,asset,5,now);
            Check(intents.Take(uuid,intent.Token,acct,character,session,now.AddMinutes(2))==null,"gov vehicle token expires");
            scope.Login="not_owner";Check(Sell()==null,"gov vehicle wrong account");scope.Login=login;
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Demorgan,1).Update();
            Check(Sell()==null&&Unchanged(),"gov vehicle rejects persisted demorgan");
            db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Demorgan,0).Update();
            scope.Vip=4;scope.Amount=600;Check(Sell()==null&&Unchanged(),"gov vehicle stale VIP");scope.Vip=3;scope.Amount=500;
            scope.MarketPrice=2000;Check(Sell()==null&&Unchanged(),"gov vehicle stale quoted amount");scope.MarketPrice=1000;
            scope.Vehicle.Owner="Other_Car";Check(Sell()==null&&Unchanged(),"gov vehicle stale owner");scope.Vehicle.Owner=owner;
            scope.Vehicle.KeyNum=3;Check(Sell()==null&&Unchanged(),"gov vehicle stale key");scope.Vehicle.KeyNum=4;
            scope.Vehicle.Number="GOVCAR02";Check(Sell()==null&&Unchanged(),"gov vehicle stale plate");scope.Vehicle.Number="GOVCAR01";
            scope.Vehicle.Model="neon";Check(Sell()==null&&Unchanged(),"gov vehicle stale model");scope.Vehicle.Model="adder";
            // A concurrent ownership or plate swap that has the row lock first
            // must invalidate the old quote rather than delete the newer asset.
            using(var swapDb=new ServerBD("MainDB"))
            {
                using var swapTx=swapDb.BeginTransaction();
                swapDb.Vehicles.Where(v=>v.AutoId==car).Set(v=>v.Holder,"Other_Car").Set(v=>v.Number,"GOVCAR03").Update();
                var attempted=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return VehicleGovSaleStore.Release(waiting,scope,token);});
                await Task.Delay(50);
                swapTx.Commit();
                var stale=await attempted;
                Check(stale==null&&db.Vehicles.Any(v=>v.AutoId==car&&v.Holder=="Other_Car"&&v.Number=="GOVCAR03")&&
                    !db.GetTable<PayoutRow>().Any(r=>r.Source==source),"gov vehicle concurrent ownership and plate swap wins over stale quote");
                db.Vehicles.Where(v=>v.AutoId==car).Set(v=>v.Holder,owner).Set(v=>v.Number,"GOVCAR01").Update();
                Check(AdminClearVehicleStore.Same(db.Vehicles.Single(v=>v.AutoId==car),scope.Vehicle),"gov vehicle exact test fixture restored after concurrent swap");
            }

            Check(VehicleGovSaleStore.IsTrunkName("VEHICLE_ govcar01 ",car,"GOVCAR01")&&
                VehicleGovSaleStore.IsTrunkName("vehicle_"+car,car,"GOVCAR01")&&
                !VehicleGovSaleStore.IsTrunkName("vehicle_"+other,car,"GOVCAR01"),"gov vehicle exact canonical/alias pending scope");
            var refs=scope.ReferencedGarages;scope.ReferencedGarages=refs.Take(1).ToArray();Check(Sell()==null&&Unchanged(),"gov vehicle omitted garage");scope.ReferencedGarages=refs;
            refs[1].Slots="{}";Check(Sell()==null&&Unchanged(),"gov vehicle stale garage slots");refs[1].Slots=original;
            int ticket=db.InsertWithInt32Identity(new Vehicletickets{VehAutoId=car,VehNumber="GOVCAR01",Model="adder",HolderAutoId=uuid,HolderName=owner,PolicAutoId=uuid,PolicName=owner,Text="",Link="",Time=now,Price=100,IsEvac=false,Toggled=false,Type=0});
            Check(Sell()==null&&Unchanged(),"gov vehicle unpaid ticket");db.Vehicleticket.Where(t=>t.AutoId==ticket).Set(t=>t.Toggled,true).Update();
            int auction=db.InsertWithInt32Identity(new Auctions{Type=2,ElementId=car,CreateUUID=uuid,Title="gov conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="",IsEnd=false});
            Check(Sell()==null&&Unchanged(),"gov vehicle active auction");db.Auctions.Where(t=>t.AutoId==auction).Delete();
            db.Insert(new InventoryTradeRow{Id=trade,First=uuid,Second=uuid+1,State=0});
            Check(Sell()==null&&Unchanged(),"gov vehicle pending trade");db.GetTable<InventoryTradeRow>().Where(t=>t.Id==trade).Delete();
            int item=db.InsertWithInt32Identity(new ItemsData{DataId="vehicle_"+car,Location="vehicle",SlotId=0,ItemId=-5,ItemCount=1,ItemData=""});
            int nested=db.InsertWithInt32Identity(new ItemsData{DataId="backpack_"+item,Location="backpack",SlotId=0,ItemId=3,ItemCount=1,ItemData=""});
            Check(Sell()==null&&Unchanged()&&db.ItemsData.Any(i=>i.AutoId==nested),"gov vehicle rejects nested nonempty trunk");
            db.ItemsData.Where(i=>i.AutoId==item||i.AutoId==nested).Delete();
            int alias=db.InsertWithInt32Identity(new ItemsData{DataId="vehicle_GOVCAR01",Location="vehicle",SlotId=0,ItemId=3,ItemCount=1,ItemData=""});
            Check(Sell()==null&&Unchanged()&&db.ItemsData.Any(i=>i.AutoId==alias),"gov vehicle rejects legacy plate alias trunk");db.ItemsData.Where(i=>i.AutoId==alias).Delete();
            int plate=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+uuid,Location="inventory",SlotId=0,ItemId=272,ItemCount=1,ItemData="govcar01"});
            Check(Sell()==null&&Unchanged(),"gov vehicle rejects duplicate physical plate");db.ItemsData.Where(i=>i.AutoId==plate).Delete();
            var oldReceipt=PayoutStore.Enqueue(db,source,uuid,500,false,"government vehicle sale");
            Check(oldReceipt!=null&&Sell()==null&&db.Vehicles.Any(v=>v.AutoId==car),"gov vehicle preexisting receipt refuses destructive replay");
            db.GetTable<PayoutRow>().Where(r=>r.Source==source).Delete();
            Check(PurchaseStore.ExactAccount(db,login)==login&&PropertySaleRules.AccountOwns(db.Accounts.Single(a=>a.Login==login),uuid)&&db.Accounts.Single(a=>a.Login==login).Viplvl==3,"gov vehicle valid account fixture");
            Check((db.Characters.Single(c=>c.Uuid==uuid).Demorgan??0)==0&&!db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==uuid||r.Second==uuid)),"gov vehicle valid actor and trade fixture");
            Check(AdminClearVehicleStore.Same(db.Vehicles.Single(v=>v.AutoId==car),scope.Vehicle)&&!db.Auctions.Any(r=>!r.IsEnd&&r.Type==2&&r.ElementId==car)&&!db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==car&&!t.Toggled),"gov vehicle valid asset and ticket fixture");
            Check(PurchaseStore.CountPlateVehicles(db,"GOVCAR01")==1&&PurchaseStore.CountPlateItems(db,"GOVCAR01")==0&&!db.GetTable<PayoutRow>().Any(r=>r.Source==source),"gov vehicle valid plate and receipt fixture");
            var actualGarages=AdminClearVehicleStore.ReadExternalGarages(db,new[]{scope.Vehicle},Array.Empty<AdminClearHouseSnapshot>());
            Check(actualGarages!=null&&actualGarages.Length==refs.Length&&actualGarages.Zip(refs,(x,y)=>x.Id==y.Id&&x.Slots==y.Slots&&x.BaseType==y.BaseType&&x.Upgrade==y.Upgrade).All(v=>v),"gov vehicle valid garage fixture");
            var actualTrunk=AdminClearInventoryStore.ReadVehicleScope(db,scope.Vehicle);
            Check(actualTrunk!=null&&actualTrunk.Rows.Length==0,"gov vehicle valid empty trunk fixture");
            db.Execute($"CREATE TRIGGER {fault} BEFORE INSERT ON system_payouts FOR EACH ROW BEGIN IF NEW.source='{source}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='gov payout forced failure'; END IF; END");
            try
            {
                bool govFailed=false;try{Sell();}catch(Exception){govFailed=true;}
                Check(govFailed,"gov vehicle payout trigger reached");
                Check(Unchanged(),"gov vehicle payout failure rolls back asset and all slots");
            }
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");try{return VehicleGovSaleStore.Release(conn,scope,token);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=race.Single(x=>x!=null);
            Check(done.Payout.Amount==500&&!done.Payout.Settled&&!db.Vehicles.Any(v=>v.AutoId==car)&&db.Vehicles.Any(v=>v.AutoId==other)&&
                db.Garages.Single(g=>g.Id==firstGarage).CarSlots==otherOnly&&db.Garages.Single(g=>g.Id==secondGarage).CarSlots==otherOnly&&
                db.Garages.Single(g=>g.Id==thirdGarage).CarSlots==otherOnly&&db.Characters.Single(c=>c.Uuid==uuid).Money==100,
                "gov vehicle commits one receipt and exact asset/slot removal, no premature cash");
            Check(Sell()==null&&PayoutStore.SettleWallet(db,source,uuid,100).Applied&&!PayoutStore.SettleWallet(db,source,uuid,600).Applied&&
                db.Characters.Single(c=>c.Uuid==uuid).Money==600,"gov vehicle receipt settles exactly once");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.GetTable<PayoutRow>().Where(r=>r.Source==source).Delete();
            db.Vehicleticket.Where(t=>t.VehAutoId==car).Delete();db.Auctions.Where(t=>t.Type==2&&t.ElementId==car).Delete();
            db.GetTable<InventoryTradeRow>().Where(t=>t.Id==tag+"_gov_vehicle_trade").Delete();
            db.ItemsData.Where(i=>i.DataId=="vehicle_"+car||i.DataId=="vehicle_GOVCAR01"||i.DataId=="char_"+uuid).Delete();
            db.Garages.Where(g=>g.Id==firstGarage||g.Id==secondGarage||g.Id==thirdGarage).Delete();
            db.Vehicles.Where(v=>v.AutoId==car||v.AutoId==other).Delete();
            db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==uuid).Delete();
        }
    }
    {
        using var db=new ServerBD("MainDB");
        const string fromName="Shop_Seller",toName="Shop_Buyer";
        string fromLogin=tag+"_shop_seller",toLogin=tag+"_shop_buyer",fault=tag+"_biz_sale_fail";
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Shop','Seller',100,'','[]',0)");
        int fromUuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Shop','Buyer',1000,'','[]',0)");
        int toUuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,adminlvl) VALUES ('Shop','Other',200,'','[]',0)");
        int otherUuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var fromAccount=NewAccount(fromLogin,fromLogin+"@example.invalid");fromAccount.Character1=fromUuid;db.Insert(fromAccount);
        var toAccount=NewAccount(toLogin,toLogin+"@example.invalid");toAccount.Character1=toUuid;db.Insert(toAccount);
        int bank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=250}),otherBank=db.InsertWithInt32Identity(new Moneys{Type=3,Holder="",Balance=5});
        int asset=991000+fromUuid,otherAsset=asset+1,bizLot=0;string fromList="["+asset+"]",otherList="["+otherAsset+"]";
        const string products="[{\"Name\":\"Test\",\"Lefts\":3}]",orders="[{\"Name\":\"Test\",\"Amount\":1}]";
        var scope=new BusinessSaleSnapshot{Operation=Guid.NewGuid(),Seller=fromUuid,Buyer=toUuid,SellerName=fromName,BuyerName=toName,SellerLogin=fromLogin,BuyerLogin=toLogin,
            BuyerVip=0,Id=asset,Type=0,MarketPrice=200,Price=300,BankId=bank,BankHolder="",Balance=250,SellerBusinesses=fromList,BuyerBusinesses="[]",Products=products,Orders=orders};
        Guid originalToken=scope.Operation;
        var intents=new PropertyDealIntentStore();var sellerSession=new object();var buyerSession=new object();var bizRef=new object();
        var offer=intents.Issue(PropertyDealKind.Business,scope,sellerSession,buyerSession,bizRef,2,now);
        Check(offer!=null&&intents.Take(PropertyDealKind.House,toUuid,offer.Token,now)==null&&intents.Take(PropertyDealKind.Business,fromUuid,offer.Token,now)==null,"property sale token is type and buyer scoped");
        Check(offer.Matches(sellerSession,buyerSession,bizRef,2)&&!offer.Matches(sellerSession,buyerSession,new object(),2)&&!offer.Matches(sellerSession,buyerSession,bizRef,3),"property sale binds exact session, object and ownership epoch");
        Check(intents.Issue(PropertyDealKind.Business,scope,sellerSession,buyerSession,bizRef,2,now)==null,"property sale refuses overlapping quote");
        Check(intents.HasPending(fromUuid,now)&&intents.HasPending(toUuid,now)&&!intents.HasPending(toUuid,now.AddMinutes(2)),"property sale presence expires for both participants");
        scope.Price=301;Check(offer.Price==300,"property sale quote remains immutable");scope.Price=300;
        Check(intents.Take(PropertyDealKind.Business,toUuid,offer.Token,now)==offer&&intents.Take(PropertyDealKind.Business,toUuid,offer.Token,now)==null,"property sale token consumed once");
        offer=intents.Issue(PropertyDealKind.Business,scope,sellerSession,buyerSession,bizRef,2,now);
        Check(intents.Take(PropertyDealKind.Business,toUuid,offer.Token,now.AddMinutes(2))==null,"property sale token expires");
        try
        {
            db.Characters.Where(c=>c.Uuid==fromUuid).Set(c=>c.Biz,fromList).Update();db.Characters.Where(c=>c.Uuid==otherUuid).Set(c=>c.Biz,otherList).Update();
            db.Insert(new Businesses{Id=asset,Owner=fromName,Type=0,Sellprice=200,Money=bank,Products=products,Orders=orders,Enterpoint="{}",Unloadpoint="{}"});
            db.Insert(new Businesses{Id=otherAsset,Owner="Shop_Other",Type=0,Sellprice=100,Money=otherBank,Products="[]",Orders="[]",Enterpoint="{}",Unloadpoint="{}"});
            bool Unchanged()=>db.Businesses.Single(b=>b.Id==asset).Owner==fromName&&db.Businesses.Single(b=>b.Id==asset).Products==products&&db.Businesses.Single(b=>b.Id==asset).Orders==orders&&
                db.Characters.Single(c=>c.Uuid==fromUuid).Biz==fromList&&db.Characters.Single(c=>c.Uuid==toUuid).Biz=="[]"&&db.Characters.Single(c=>c.Uuid==fromUuid).Money==100&&
                db.Characters.Single(c=>c.Uuid==toUuid).Money==1000&&db.Money.Single(m=>m.Id==bank).Balance==250&&
                !db.GetTable<PropertySaleReceipt>().Any(r=>r.Token==scope.Operation.ToString("N"));
            BusinessSaleResult Buy(int buyerCash=1000,int sellerCash=100)=>BusinessSaleStore.Buy(db,scope,buyerCash,sellerCash);
            scope.BuyerLogin=fromLogin;Check(Buy()==null&&Unchanged(),"business sale rejects same/foreign account");scope.BuyerLogin=toLogin;
            scope.Price=199;Check(Buy()==null&&Unchanged(),"business sale rejects below market price");scope.Price=300;
            scope.BuyerVip=6;Check(Buy()==null&&Unchanged(),"business sale rejects invalid VIP");scope.BuyerVip=1;Check(Buy()==null&&Unchanged(),"business sale rejects stale VIP");scope.BuyerVip=0;
            Check(Buy(299)==null&&Buy(999)==null&&Unchanged(),"business sale rejects insufficient and stale cash");
            scope.SellerBusinesses="[]";Check(Buy()==null&&Unchanged(),"business sale rejects incomplete seller list");scope.SellerBusinesses=fromList;
            scope.BuyerBusinesses="["+asset+"]";Check(Buy()==null&&Unchanged(),"business sale rejects incorrect buyer list");scope.BuyerBusinesses="[]";
            scope.SellerName="Shop_Other";Check(Buy()==null&&Unchanged(),"business sale rejects foreign owner");scope.SellerName=fromName;
            scope.MarketPrice=199;Check(Buy()==null&&Unchanged(),"business sale rejects stale market price");scope.MarketPrice=200;
            scope.Products="[]";Check(Buy()==null&&Unchanged(),"business sale rejects stale stock");scope.Products=products;
            scope.Orders="[]";Check(Buy()==null&&Unchanged(),"business sale rejects stale orders");scope.Orders=orders;
            scope.Balance=249;Check(Buy()==null&&Unchanged(),"business sale rejects stale reserve");scope.Balance=250;
            scope.BankHolder="Foreign";Check(Buy()==null&&Unchanged(),"business sale rejects wrong reserve holder");scope.BankHolder="";
            db.Characters.Where(c=>c.Uuid==otherUuid).Set(c=>c.Bank,bank).Update();
            Check(Buy()==null&&Unchanged(),"business sale rejects reserve shared with character bank");
            db.Characters.Where(c=>c.Uuid==otherUuid).Set(c=>c.Bank,0).Update();
            scope.SellerBusinesses="["+asset+","+asset+"]";Check(Buy()==null&&Unchanged(),"business sale rejects duplicate owner list");scope.SellerBusinesses=fromList;
            string takenOrders="[ {\"Name\":\"Test\",\"Amount\":1,\"Taked\":true} ]";
            db.Businesses.Where(b=>b.Id==asset).Set(b=>b.Orders,takenOrders).Update();scope.Orders=takenOrders;
            Check(Buy()==null&&db.Businesses.Single(b=>b.Id==asset).Owner==fromName,"business sale rejects legacy accepted order");
            db.Businesses.Where(b=>b.Id==asset).Set(b=>b.Orders,orders).Update();scope.Orders=orders;
            db.Characters.Where(c=>c.Uuid==toUuid).Set(c=>c.Demorgan,1).Update();
            Check(Buy()==null&&Unchanged(),"business sale rejects imprisoned buyer");db.Characters.Where(c=>c.Uuid==toUuid).Set(c=>c.Demorgan,0).Update();
            string activeTrade=tag+"_biz_trade";
            db.Insert(new InventoryTradeRow{Id=activeTrade,First=fromUuid,Second=toUuid,State=0});
            try{Check(Buy()==null&&Unchanged(),"business sale rejects competing inventory trade");}
            finally{db.GetTable<InventoryTradeRow>().Where(r=>r.Id==activeTrade).Delete();}
            db.Businesses.Where(b=>b.Id==otherAsset).Set(b=>b.Money,bank).Update();
            Check(Buy()==null&&Unchanged(),"business sale rejects shared reserve");db.Businesses.Where(b=>b.Id==otherAsset).Set(b=>b.Money,otherBank).Update();
            db.Characters.Where(c=>c.Uuid==otherUuid).Set(c=>c.Biz,"["+otherAsset+","+asset+"]").Update();
            Check(Buy()==null&&Unchanged(),"business sale rejects foreign persisted asset claim");db.Characters.Where(c=>c.Uuid==otherUuid).Set(c=>c.Biz,otherList).Update();
            db.Businesses.Where(b=>b.Id==otherAsset).Set(b=>b.Owner,toName).Update();
            db.Characters.Where(c=>c.Uuid==toUuid).Set(c=>c.Biz,otherList).Update();scope.BuyerBusinesses=otherList;
            Check(Buy()==null&&db.Businesses.Single(b=>b.Id==asset).Owner==fromName,"business sale rejects exhausted buyer capacity");
            db.Businesses.Where(b=>b.Id==otherAsset).Set(b=>b.Owner,"Shop_Other").Update();db.Characters.Where(c=>c.Uuid==toUuid).Set(c=>c.Biz,"[]").Update();scope.BuyerBusinesses="[]";
            bizLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=asset,CreateUUID=fromUuid,Title="deal conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(Buy()==null&&Unchanged(),"business sale rejects active auction");db.Auctions.Where(r=>r.AutoId==bizLot).Delete();
            bizLot=db.InsertWithInt32Identity(new Auctions{Type=1,ElementId=otherAsset,CreateUUID=otherUuid,LastBetUUID=toUuid,Title="bid conflict",Text="",Image="",Time=now.AddHours(1),CreatePrice=100,LastPrice=100,BetsData="[]",EscrowHolder="Государство",IsEnd=false});
            Check(Buy()==null&&Unchanged(),"business sale reserves capacity for active auction bid");db.Auctions.Where(r=>r.AutoId==bizLot).Delete();
            db.Characters.Where(c=>c.Uuid==fromUuid).Set(c=>c.Money,int.MaxValue-100).Update();
            Check(Buy(1000,int.MaxValue-100)==null&&db.Businesses.Single(b=>b.Id==asset).Owner==fromName,"business sale rejects seller overflow");db.Characters.Where(c=>c.Uuid==fromUuid).Set(c=>c.Money,100).Update();
            db.Execute($"CREATE TRIGGER {fault} BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid={fromUuid} AND OLD.money<>NEW.money THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced seller credit failure'; END IF; END");
            try{bool bizFailed=false;try{Buy();}catch(Exception){bizFailed=true;}Check(bizFailed&&Unchanged(),"business sale rolls back receipt, both lists, ownership and buyer debit");}
            finally{db.Execute($"DROP TRIGGER IF EXISTS {fault}");}
            var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
                using var conn=new ServerBD("MainDB");try{return BusinessSaleStore.Buy(conn,scope,1000,100);}
                catch(MySqlConnector.MySqlException){return null;}catch(MySql.Data.MySqlClient.MySqlException){return null;}
            })));
            var done=race.Single(x=>x!=null);
            Check(done.SellerBusinesses.Count==0&&done.BuyerBusinesses.SequenceEqual(new[]{asset})&&db.Businesses.Single(b=>b.Id==asset).Owner==toName&&
                db.Businesses.Single(b=>b.Id==asset).Products==products&&db.Businesses.Single(b=>b.Id==asset).Orders==orders&&
                db.Money.Single(m=>m.Id==bank).Balance==250&&db.Characters.Single(c=>c.Uuid==fromUuid).Money==400&&db.Characters.Single(c=>c.Uuid==toUuid).Money==700&&
                db.GetTable<PropertySaleReceipt>().Count(r=>r.Token==scope.Operation.ToString("N"))==1&&db.Businesses.Single(b=>b.Id==otherAsset).Owner=="Shop_Other",
                "business sale settles once preserving stock, orders, reserve and unrelated asset");
            db.Businesses.Where(b=>b.Id==asset).Set(b=>b.Owner,fromName).Update();
            db.Characters.Where(c=>c.Uuid==fromUuid).Set(c=>c.Biz,fromList).Set(c=>c.Money,100).Update();
            db.Characters.Where(c=>c.Uuid==toUuid).Set(c=>c.Biz,"[]").Set(c=>c.Money,1000).Update();
            Check(Buy()==null&&db.Businesses.Single(b=>b.Id==asset).Owner==fromName,"business sale receipt rejects replay after reacquisition");
            scope.Operation=Guid.NewGuid();
            Check(Buy()!=null&&db.GetTable<PropertySaleReceipt>().Count(r=>r.AssetId==asset&&r.Kind==1)==2,"a distinct later consent can sell the reacquired business");
        }
        finally
        {
            db.Execute($"DROP TRIGGER IF EXISTS {fault}");db.Auctions.Where(r=>r.AutoId==bizLot).Delete();
            db.GetTable<PropertySaleReceipt>().Where(r=>r.Token==scope.Operation.ToString("N")||r.Token==originalToken.ToString("N")).Delete();
            db.Businesses.Where(b=>b.Id==asset||b.Id==otherAsset).Delete();db.Money.Where(m=>m.Id==bank||m.Id==otherBank).Delete();
            db.Characters.Where(c=>c.Uuid==fromUuid||c.Uuid==toUuid||c.Uuid==otherUuid).Delete();db.Accounts.Where(a=>a.Login==fromLogin||a.Login==toLogin).Delete();
        }
    }
    await HouseSaleTests.Run(tag,now,NewAccount,Check);
    await RealtorInfoTests.Run(tag,now,NewAccount,Check);
    VehicleIdleTests.Run(tag,Check);
    Console.WriteLine($"{count} database integration checks passed.");
} finally {
    using var db=new ServerBD("MainDB");
    db.Execute($"DROP TRIGGER IF EXISTS {trigger}");
    if(itemId>0) { db.Notes.Where(x=>x.ItemId==itemId).Delete(); db.ItemsData.Where(x=>x.AutoId==itemId).Delete(); }
    db.Sessions.Where(x=>x.Login==tag).Delete();
    db.GetTable<SapperRoundRow>().Where(r=>r.Login==tag).Delete();
    db.Accounts.Where(x=>x.Login==tag || x.Login==tag+"x").Delete();
    db.PromocodesNew.Where(x=>x.Promo==tag).Delete();
    db.Money.Where(x=>x.Holder==tag).Delete();
}
