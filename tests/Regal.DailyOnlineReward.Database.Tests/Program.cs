using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Character;

if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
   !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
string tag="daily_"+Guid.NewGuid().ToString("N")[..12],day=null,next=null,prior=null;
int first=0,second=0,foreign=0;
var now=DateTime.UtcNow;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
string Token()=>Guid.NewGuid().ToString("N");
int Balance(){using var db=new ServerBD("MainDB");return db.Accounts.Single(a=>a.Login==tag).Redbucks;}
DailyOnlineRewardSnapshot Commit(string d,int uuid,int expected,int elapsed,string token=null)
{using var db=new ServerBD("MainDB");return DailyOnlineRewardStore.Commit(db,tag,uuid,expected,d,token??Token(),elapsed);}
int Character(ServerBD db,string suffix)
{
    db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,exp,licenses,SelectedQuest,biz) VALUES (@name,'RB',1000,0,0,'[]','','[]')",new DataParameter("name",tag+suffix));
    return db.Execute<int>("SELECT LAST_INSERT_ID()");
}
try
{
    using(var db=new ServerBD("MainDB"))
    {
        Check(RbHistoryStore.Configure(db),"RB history capture installed for actual reward operations");
        day=db.GetTable<DailyOnlineRewardConfig>().Single(c=>c.Id==1).FirstRewardDay;
        next=DateTime.Parse(day).AddDays(1).ToString("yyyy-MM-dd");
        prior=DateTime.Parse(day).AddDays(-1).ToString("yyyy-MM-dd");
        first=Character(db,"A");second=Character(db,"B");foreign=Character(db,"C");
        db.Insert(new global::Database.Accounts{Login=tag,Email=tag+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,
            Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=first,Character2=second,Character3=-2,
            Characters=$"[{first},{second},-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,
            CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=1234});
    }
    Check(!Commit(prior,first,1234,3600000).Enabled&&Balance()==1234,"prior legacy-day balance preserved; no historical backfill");
    Check(Commit(day,foreign,1234,60000)==null,"unowned character rejected");
    Check(Commit(day,first,1234,3600000).ActiveMilliseconds==3600000,"first hour persisted");
    Check(Commit(day,second,1234,59*60000).ActiveMilliseconds==119*60000&&Balance()==1234,"reconnect with different owned character shares 119 minutes");
    var token=Token();
    var a=Commit(day,first,1234,60000,token);
    Check(a.ActiveMilliseconds==120*60000&&a.Claimed==1&&a.Credit==150&&Balance()==1384,"first award and progress commit atomically");
    Check(Commit(day,first,1234,60000,token).Balance==1384&&Balance()==1384,"lost acknowledgement recovered from exact receipt");
    Check(Commit(day,first,1384,60000,token).ActiveMilliseconds==120*60000&&Balance()==1384,"replay cannot add time/credit");
    bool invalid=false;try{Commit(day,second,1384,60000,token);}catch{invalid=true;}
    Check(invalid&&Balance()==1384,"receipt not reusable across actor swap");
    Check(Commit(day,second,1384,59*60000).ActiveMilliseconds==179*60000&&Balance()==1384,"179 minutes no second reward");
    string trigger="fail_daily_"+tag;
    using(var db=new ServerBD("MainDB"))db.Execute($"CREATE TRIGGER {trigger} BEFORE INSERT ON daily_online_reward_receipts FOR EACH ROW BEGIN IF NEW.login='{tag}' AND NEW.credit=250 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='daily test rollback'; END IF; END");
    var last=Token();bool fail=false;try{Commit(day,first,1384,60000,last);}catch{fail=true;}
    Check(fail&&Balance()==1384&&Commit(day,second,1384,0).ActiveMilliseconds==179*60000,"receipt failure rolls back time and credit");
    using(var db=new ServerBD("MainDB"))db.Execute($"DROP TRIGGER {trigger}");
    // Two concurrent attempts for the same final reservation; the account row
    // serializes both, and the second must recover the existing receipt.
    var tasks=Enumerable.Range(0,2).Select(_=>Task.Run(()=>Commit(day,first,1384,60000,last))).ToArray();
    Task.WaitAll(tasks);
    Check(tasks.All(x=>x.Result.Claimed==3&&x.Result.Balance==1634)&&Balance()==1634,"same receipt concurrent retry pays only one 250 RB");
    Check(Commit(day,second,1634,3600000).Credit==0&&Balance()==1634,"400 RB daily account cap survives character switch");
    Check(Commit(next,second,1634,0).ActiveMilliseconds==0,"06:00 next day starts empty while historical row survives");
    Check(Commit(day,first,1634,0).Claimed==3,"historical day remains immutable against repeat credit");
    using(var db=new ServerBD("MainDB"))
    {
        var credits=RbHistoryStore.ReadOwned(db,tag,first,1,"Ежедневная награда","").Rows;
        Check(credits.Length==2&&credits.Select(r=>r.Amount).OrderBy(n=>n).SequenceEqual(new long[]{150,250})&&credits.All(r=>r.Reason==RbHistoryStore.Daily),"exact 150/250 RB history, no duplicate replay or rolled-back award");
        Check(RbHistoryStore.ReadOwned(db,tag,second,1,"Ежедневная награда","").Rows.Length==2&&RbHistoryStore.ReadOwned(db,tag,foreign,1,"","")==null,"account history shared only by owned characters");
    }
    Console.WriteLine("PASS: daily online transaction suite");
}
finally
{
    using var db=new ServerBD("MainDB");
    db.Execute($"DROP TRIGGER IF EXISTS fail_daily_{tag}");
    db.GetTable<DailyOnlineRewardReceipt>().Where(x=>x.Login==tag).Delete();
    db.GetTable<DailyOnlineRewardRow>().Where(x=>x.Login==tag).Delete();
    db.Accounts.Where(a=>a.Login==tag).Delete();
    if(first>0||second>0||foreign>0)db.Characters.Where(c=>c.Uuid==first||c.Uuid==second||c.Uuid==foreign).Delete();
}
