using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using System.Text.Json;

if (Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME") != "regal_exam_test" ||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST") != "127.0.0.1" ||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port) || port == 3306 || port < 1024 || port > 65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config = new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings = new DatabaseSettings(new[] {config});
var tag="exam_"+Guid.NewGuid().ToString("N")[..12];
var now=DateTime.Now;
var initial="[false,false,false,false,false,false,true,false,false]";
int uuid=0, checks=0;
void Check(bool ok,string name) { if(!ok) throw new Exception("FAIL: "+name); Console.WriteLine("PASS: "+name); checks++; }
Characters Get() { using var db=new ServerBD("MainDB");return db.Characters.Single(x=>x.Uuid==uuid); }
var runtime=LicenseSnapshotRules.Decode(initial);
var baseline=LicenseSnapshotRules.Normalize(runtime);
void Publish(List<bool> snapshot){runtime=snapshot;baseline=LicenseSnapshotRules.Normalize(snapshot);}
ExamStoreStatus Pay(int cash,int category=1,string login=null) {
    using var db=new ServerBD("MainDB");
    var result=DrivingExamStore.Pay(db,login??tag,uuid,cash,category,500,baseline,runtime,out var snapshot);
    if(snapshot!=null)Publish(snapshot);return result;
}
ExamStoreStatus Award(int cash,int category=1,string login=null) {
    using var db=new ServerBD("MainDB");
    var result=DrivingExamStore.Award(db,login??tag,uuid,cash,category,baseline,runtime,out var snapshot);
    if(snapshot!=null)Publish(snapshot);return result;
}
void SetDbLicense(int index,bool value) {
    using var db=new ServerBD("MainDB");
    var rights=LicenseSnapshotRules.Decode(db.Characters.Single(c=>c.Uuid==uuid).Licenses);
    rights[index]=value;db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Licenses,JsonSerializer.Serialize(rights)).Update();
}
try
{
    using(var db=new ServerBD("MainDB"))
    {
        db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,licenses,SelectedQuest,biz) VALUES (@name,'Exam',1500,3,@licenses,'','[]')",
            new DataParameter("name",tag),new DataParameter("licenses",initial));
        uuid=db.Execute<int>("SELECT LAST_INSERT_ID()");
        var user=new global::Database.Accounts {Login=tag,Email=tag+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,
            Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=uuid,Character2=-1,Character3=-2,
            Characters=$"[{uuid},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,
            CollectionGifts="[]",ReceivedAward="[]",Unique=tag[..16],ExitDate=now,Ga=""};
        db.Insert(user);
    }
    Check(Pay(1500,1,"not_owner")==ExamStoreStatus.Rejected,"missing/unauthorized owner rejected");
    Check(Award(1500,1,"not_owner")==ExamStoreStatus.Rejected,"unauthorized award rejected");
    Check(Pay(1500,3)==ExamStoreStatus.Rejected,"non-driving category rejected");
    Check(Award(1500,-1)==ExamStoreStatus.Rejected,"invalid award category rejected");
    Check(Pay(1500)==ExamStoreStatus.Applied,"fee commits");
    Check(Get().Money==1000 && Get().Licenses==initial,"fee durable, no license yet");
    Check(Pay(1500)==ExamStoreStatus.ReloadRequired,"stale/replayed debit rejected");
    Check(Get().Money==1000,"stale debit did not charge");
    Check(Award(1500)==ExamStoreStatus.ReloadRequired,"award on stale wallet rejected");
    Check(Award(1000)==ExamStoreStatus.Applied,"license durable");
    var after=JsonSerializer.Deserialize<bool[]>(Get().Licenses);
    Check(after[1] && after[6] && !after[0] && !after[2] && Get().Money==1000,"award changes only correct license; other licenses and wallet preserved");
    Check(Pay(1000)==ExamStoreStatus.AlreadyLicensed && Get().Money==1000,"already licensed cannot pay again");
    Check(Award(1000)==ExamStoreStatus.AlreadyLicensed,"already licensed cannot grant again");
    runtime[4]=true; SetDbLicense(5,true); // independent legitimate grants before fee
    var capturedBaseline=baseline.ToList();var capturedRuntime=runtime.ToList();
    ExamStoreStatus CompetingPay(){
        using var conn=new ServerBD("MainDB");
        var result=DrivingExamStore.Pay(conn,tag,uuid,1000,0,500,capturedBaseline,capturedRuntime,out var snapshot);
        if(snapshot!=null)Publish(snapshot);return result;
    }
    var results=await Task.WhenAll(Task.Run(CompetingPay),Task.Run(CompetingPay));
    Check(results.Count(x=>x==ExamStoreStatus.Applied)==1 && Get().Money==500,"concurrent stale debit commits once");
    Check(runtime[4]&&runtime[5]&&LicenseSnapshotRules.Decode(Get().Licenses).SequenceEqual(runtime),"fee merges runtime and DB grants and publishes complete baseline");
    runtime[4]=false;SetDbLicense(5,false);runtime[7]=true;SetDbLicense(8,true);
    Check(Award(500,0)==ExamStoreStatus.Applied,"award merges concurrent license changes");
    Check(runtime[0]&&!runtime[4]&&!runtime[5]&&runtime[7]&&runtime[8]&&LicenseSnapshotRules.Decode(Get().Licenses).SequenceEqual(runtime),"award preserves revoke/grant on both sides and cache matches durable row");
    // Ordinary save is part of the same protocol; a stale runtime snapshot must not restore DB revocations.
    var staleBase=baseline.ToList();var staleLive=runtime.ToList();
    SetDbLicense(7,false);runtime[6]=false;
    using(var db=new ServerBD("MainDB"))
    {
        Check(LicenseSnapshotStore.Save(db,uuid,baseline,runtime,out var saved),"ordinary save merges");
        Publish(saved);
        Check(!runtime[6]&&!runtime[7]&&runtime[8],"ordinary save keeps both revocations");
        Check(LicenseSnapshotStore.Save(db,uuid,staleBase,staleLive,out var staleSaved),"stale save is reconciled");
        Publish(staleSaved);
        Check(!runtime[6]&&!runtime[7],"stale save cannot resurrect licenses");
        Check(!LicenseSnapshotStore.Save(db,uuid,null,staleLive,out var unknown)&&unknown==null,"divergence without baseline fails closed");
    }
    SetDbLicense(2,true);
    Check(Award(500,2)==ExamStoreStatus.AlreadyLicensed && runtime[2],"independent grant of target prevents duplicate award");
    using(var db=new ServerBD("MainDB"))
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Licenses,"bad-json").Update();
    Check(Pay(500,2)==ExamStoreStatus.ReloadRequired && Award(500,2)==ExamStoreStatus.ReloadRequired && Get().Money==500,"malformed license state fails closed");
    using(var db=new ServerBD("MainDB"))
    {
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Licenses,initial).Update();
        Publish(LicenseSnapshotRules.Decode(initial));
        db.Execute("CREATE TRIGGER exam_fail_update BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid="+uuid+" AND (NEW.money<>OLD.money OR NEW.licenses<>OLD.licenses) THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='exam test rollback'; END IF; END");
    }
    bool failed=false;try{Pay(500,2);}catch(Exception){failed=true;}
    Check(failed && Get().Money==500,"DB debit failure rolls back");
    failed=false;try{Award(500,2);}catch(Exception){failed=true;}
    Check(failed && Get().Licenses==initial,"DB award failure rolls back");
    Check(failed && runtime.SequenceEqual(LicenseSnapshotRules.Decode(initial)) && baseline.SequenceEqual(runtime),"failed award does not publish cache or baseline");
    failed=false;try{using var db=new ServerBD("MainDB");var pending=runtime.ToList();pending[7]=true;LicenseSnapshotStore.Save(db,uuid,baseline,pending,out _);}catch(Exception){failed=true;}
    Check(failed && Get().Licenses==initial && !runtime[7],"failed ordinary save rolls back without publishing");
    using(var db=new ServerBD("MainDB"))db.Execute("DROP TRIGGER exam_fail_update");
    Check(Pay(500,2)==ExamStoreStatus.Applied && Get().Money==0,"exact remaining balance can pay");
    Check(Award(0,2)==ExamStoreStatus.Applied && JsonSerializer.Deserialize<bool[]>(Get().Licenses)[2],"license can commit when wallet empty after fee");
    // Case/package stores also carry full license snapshots and must reconcile before their own grant.
    using(var db=new ServerBD("MainDB"))
    {
        db.Accounts.Where(a=>a.Login==tag).Set(a=>a.Redbucks,10000).Set(a=>a.Unique,"packages_0_0").Update();
        runtime[6]=false;SetDbLicense(8,true);
        var pkg=PackageStore.Buy(db,tag,uuid,tag+"_Exam",0,10000,"packages_0_0",0,now,3,0,0,runtime,
            0,100,100,38,"{}",_=>false,_=>1,Array.Empty<int>(),now,baseline);
        Check(pkg.Applied && pkg.Licenses[1] && pkg.Licenses[7] && pkg.Licenses[8] && !pkg.Licenses[6],"package grant preserves independent grant and revocation");
        Publish(pkg.Licenses);
        var round=Guid.NewGuid().ToString("N");
        db.Insert(new CaseRewardRow{RoundId=round,Index=0,Uuid=uuid,Payload=JsonSerializer.Serialize(new CasePrize{Kind="license",Target=4,Amount=1,Sell=10,CaseId=1}),Created=now});
        runtime[7]=false;SetDbLicense(8,false);
        var claim=CaseRewardStore.Claim(db,tag,uuid,round,0,false,pkg.Cash,pkg.Rb,pkg.Level,pkg.Exp,pkg.Earned,pkg.Rank,pkg.VipDate,runtime,
            _=>1,Array.Empty<int>(),now,baseline);
        Check(claim.Applied && claim.Licenses[4] && !claim.Licenses[7] && !claim.Licenses[8],"case grant preserves both independent revocations");
        Publish(claim.Licenses);
        Check(LicenseSnapshotRules.Decode(Get().Licenses).SequenceEqual(runtime),"case/package full cache equals DB");
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Licenses,JsonSerializer.Serialize(runtime.Take(8))).Update();
        Check(LicenseSnapshotStore.Save(db,uuid,baseline,runtime,out var migrated),"ordinary save reconciles legacy eight-category row");
        Publish(migrated);
        Check(JsonSerializer.Deserialize<bool[]>(Get().Licenses).Length==9&&!runtime[8],"legacy migration adds false without inventing license");
        db.GetTable<CaseRewardRow>().Where(r=>r.Uuid==uuid).Delete();
        db.ItemsData.Where(r=>r.DataId==WarehouseStore.LocationName(uuid)).Delete();
    }
    Console.WriteLine($"{checks} driving exam database checks passed");
}
finally
{
    using var db=new ServerBD("MainDB");
    db.Execute("DROP TRIGGER IF EXISTS exam_fail_update");
    db.Accounts.Where(a=>a.Login==tag).Delete();
    if(uuid>0)db.Characters.Where(c=>c.Uuid==uuid).Delete();
}
