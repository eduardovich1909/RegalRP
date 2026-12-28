using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Character;
using System.Text.Json;

if (Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME") != "regal_exam_test" ||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST") != "127.0.0.1" ||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port) || port == 3306 || port < 1024 || port > 65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config = new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[] {config});
var tag="passive_"+Guid.NewGuid().ToString("N")[..12];
var now=DateTime.Now;
var initial="[false,false,false,false,false,false,false,false,false]";
int uuid=0, checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Characters Get(){using var db=new ServerBD("MainDB");return db.Characters.Single(c=>c.Uuid==uuid);}
PassiveStoreStatus Commit(int baseLevel,int baseExp,int liveLevel,int liveExp,int remainder,int elapsed,
    out PassiveProgressResult result,string login=null,ulong? expectedRevision=null)
{
    using var db=new ServerBD("MainDB");
    return PassiveProgressStore.Commit(db,login??tag,uuid,baseLevel,baseExp,liveLevel,liveExp,remainder,expectedRevision??Get().PassiveXpRevision,elapsed,out result,out _);
}
try
{
    using(var db=new ServerBD("MainDB"))
    {
        db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,exp,licenses,SelectedQuest,biz) VALUES (@name,'XP',1000,0,0,@licenses,'','[]')",
            new DataParameter("name",tag),new DataParameter("licenses",initial));
        uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var user=new global::Database.Accounts {Login=tag,Email=tag+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,
            Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,
            Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,
            CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=10000};
        db.Insert(user);
    }
    Check(Get().PassiveXpMs==0&&Get().PassiveXpRevision==0,"new character clock starts at zero");
    Check(Commit(0,0,0,0,0,1000,out _,"not_owner")==PassiveStoreStatus.Rejected,"foreign actor rejected");
    Check(Commit(0,0,0,0,0,0,out _)==PassiveStoreStatus.Rejected,"zero elapsed rejected");
    Check(Commit(0,0,0,0,-1,1000,out _)==PassiveStoreStatus.Rejected,"invalid remainder rejected");
    var beforeLogout=new PassiveActivityWindow();beforeLogout.Start(1);
    Check(beforeLogout.Sample(100000,true,false,120000)==0,"unverified online time not eligible");
    beforeLogout.Sample(100001,true,true,120000);
    int activeMilliseconds=0;
    for(long t=105001;t<=3640001;t+=5000)activeMilliseconds+=beforeLogout.Sample(t,true,true,120000);
    Check(activeMilliseconds==3540000,"59 minutes measured from verified activity");
    Check(Commit(0,0,0,0,0,activeMilliseconds,out var first)==PassiveStoreStatus.Applied&&first.Earned==0&&Get().PassiveXpMs==3540000,"59 active minutes persist across disconnect");
    var row=Get(); // a new connection after reconnect or restart
    var reconnectedActivity=new PassiveActivityWindow();reconnectedActivity.Start(86400000);
    Check(reconnectedActivity.Sample(86500000,true,false,120000)==0&&Get().PassiveXpMs==3540000,"offline and idle reconnect preserve remainder without credit");
    reconnectedActivity.Sample(86500001,true,true,120000);
    int resumedMilliseconds=0;
    for(long t=86505001;t<=86560001;t+=5000)resumedMilliseconds+=reconnectedActivity.Sample(t,true,true,120000);
    Check(Commit(row.Lvl.Value,row.Exp.Value,row.Lvl.Value,row.Exp.Value,row.PassiveXpMs,resumedMilliseconds,out var hour)==PassiveStoreStatus.Applied&&hour.Earned==1&&hour.Exp==1&&hour.Remainder==0,"reconnect +1 verified active minute earns exactly one");
    Check(Commit(0,0,0,0,3540000,60000,out _)==PassiveStoreStatus.ReloadRequired,"old snapshot replay rejected");
    Check(Get().Exp==1&&Get().Money==1000,"replay and passive XP never pay salary");
    Check(Commit(0,1,0,3,0,3599999,out var pending)==PassiveStoreStatus.Applied&&pending.Exp==3&&pending.Earned==0,"checkpoint preserves pending explicit quest XP");
    Check(Commit(0,3,0,3,3599999,1,out var level)==PassiveStoreStatus.Applied&&level.Level==1&&level.Exp==0&&level.Remainder==0,"level-up and remainder commit atomically");
    Check(Commit(1,0,1,0,0,3600000,out _)==PassiveStoreStatus.Applied,"full hour with unchanged remainder commits");
    Check(Commit(1,0,1,0,0,3600000,out _)==PassiveStoreStatus.ReloadRequired&&Get().Exp==1,"full-hour replay still fails via progression baseline");
    var revision=Get().PassiveXpRevision;
    Check(Commit(1,1,1,0,0,3600000,out _,expectedRevision:revision)==PassiveStoreStatus.Applied&&Get().Exp==1&&Get().PassiveXpMs==0&&Get().PassiveXpRevision==revision+1,"full hour and pending correction can leave XP and remainder unchanged but advance revision");
    Check(Commit(1,1,1,0,0,3600000,out _,expectedRevision:revision)==PassiveStoreStatus.ReloadRequired&&Get().PassiveXpRevision==revision+1,"identical snapshot replay fails by durable revision");
    using(var db=new ServerBD("MainDB"))
        db.Execute("CREATE TRIGGER passive_fail_update BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid="+uuid+" AND (NEW.passive_xp_ms<>OLD.passive_xp_ms OR NEW.passive_xp_revision<>OLD.passive_xp_revision OR NEW.lvl<>OLD.lvl OR NEW.exp<>OLD.exp) THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='passive test rollback'; END IF; END");
    bool failed=false;try{Commit(1,1,1,1,0,3600000,out _);}catch(Exception){failed=true;}
    Check(failed&&Get().Lvl==1&&Get().Exp==1&&Get().PassiveXpMs==0,"trigger failure rolls back XP and remainder");
    using(var db=new ServerBD("MainDB"))db.Execute("DROP TRIGGER passive_fail_update");
    Check(Commit(1,1,1,1,0,1000,out _)==PassiveStoreStatus.Applied&&Get().PassiveXpMs==1000,"known rolled-back transaction may be retried from exact baseline");
    Check(Commit(1,1,0,3,1000,1,out _)==PassiveStoreStatus.Applied&&Get().Lvl==0&&Get().Exp==3,"explicit admin correction is preserved, not re-inflated");
    using(var db=new ServerBD("MainDB"))
    {
        var chars=db.Characters.Where(c=>c.Uuid==uuid);
        chars.Set(c=>c.Lvl,int.MaxValue).Set(c=>c.Exp,int.MaxValue).Set(c=>c.PassiveXpMs,3599999).Update();
    }
    Check(Commit(int.MaxValue,int.MaxValue,int.MaxValue,int.MaxValue,3599999,1,out _)==PassiveStoreStatus.ReloadRequired&&Get().Exp==int.MaxValue&&Get().PassiveXpMs==3599999,"overflow fails closed without dropping earned progress");
    using(var db=new ServerBD("MainDB"))
    {
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.PassiveXpRevision,ulong.MaxValue).Update();
        Check(Commit(int.MaxValue,int.MaxValue,int.MaxValue,int.MaxValue,3599999,1,out _)==PassiveStoreStatus.ReloadRequired,"revision overflow fails closed");
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.PassiveXpRevision,revision+2).Update();
    }
    using(var db=new ServerBD("MainDB"))
    {
        var chars=db.Characters.Where(c=>c.Uuid==uuid);bool constraint=false;
        try{chars.Set(c=>c.PassiveXpMs,-1).Update();}catch(Exception){constraint=true;}
        Check(constraint,"DB rejects invalid remainder");
        chars.Set(c=>c.Lvl,3).Set(c=>c.Exp,2).Set(c=>c.PassiveXpMs,1234).Update();
        var live=LicenseSnapshotRules.Decode(initial);
        PackageResult Package(int expectedLevel,int expectedExp)=>PackageStore.Buy(db,tag,uuid,tag+"_XP",1000,10000,"packages_0_0",0,now,3,3,0,live,
            0,100,100,38,"{}",_=>false,_=>1,Array.Empty<int>(),now,live,expectedLevel,expectedExp);
        var rejected=Package(0,0);
        Check(!rejected.Applied&&rejected.ProgressConflict&&Get().PassiveXpMs==1234,"package rejects stale progression without changing clock");
        var pkg=Package(3,2);
        Check(pkg.Applied&&Get().PassiveXpMs==1234&&Get().Exp==pkg.Exp&&Get().Lvl==pkg.Level,"package explicit XP preserves passive remainder");
        var round=Guid.NewGuid().ToString("N");
        db.Insert(new CaseRewardRow{RoundId=round,Index=0,Uuid=uuid,
            Payload=JsonSerializer.Serialize(new CasePrize{Kind="exp",Amount=30,Sell=10,CaseId=1}),Created=now});
        CaseClaim Claim(int expectedLevel,int expectedExp)=>CaseRewardStore.Claim(db,tag,uuid,round,0,false,pkg.Cash,pkg.Rb,pkg.Level,pkg.Exp,pkg.Earned,pkg.Rank,pkg.VipDate,pkg.Licenses,
            _=>1,Array.Empty<int>(),now,pkg.Licenses,expectedLevel,expectedExp);
        var stale=Claim(0,0);
        Check(!stale.Applied&&stale.ProgressConflict&&db.GetTable<CaseRewardRow>().Single(r=>r.Uuid==uuid).Claimed==false,"case rejects stale progression without consuming receipt");
        var claim=Claim(pkg.Level,pkg.Exp);
        Check(claim.Applied&&Get().PassiveXpMs==1234&&Get().Exp==claim.Exp&&Get().Lvl==claim.Level,"case explicit XP preserves passive remainder");
        Check(Commit(claim.Level,claim.Exp,claim.Level,claim.Exp,1234,1000,out _)==PassiveStoreStatus.Applied&&Get().PassiveXpMs==2234,"passive checkpoint continues after explicit case and package awards");
        db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid).Delete();
        db.ItemsData.Where(r=>r.DataId==WarehouseStore.LocationName(uuid)).Delete();
    }
    Console.WriteLine($"{checks} passive XP database checks passed.");
}
finally
{
    using var db=new ServerBD("MainDB");
    db.Execute("DROP TRIGGER IF EXISTS passive_fail_update");
    db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid).Delete();
    db.ItemsData.Where(r=>r.DataId==WarehouseStore.LocationName(uuid)).Delete();
    db.Accounts.Where(a=>a.Login==tag).Delete();
    if(uuid>0)db.Characters.Where(c=>c.Uuid==uuid).Delete();
}
