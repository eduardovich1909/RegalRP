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
var tag="survival_"+Guid.NewGuid().ToString("N")[..12];
var now=DateTime.Now;
var initial="[false,false,false,false,false,false,false,false,false]";
int uuid=0, checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Characters Get(){using var db=new ServerBD("MainDB");return db.Characters.Single(c=>c.Uuid==uuid);}
SurvivalSnapshot State(){var c=Get();return new(c.SurvivalHunger,c.SurvivalThirst,c.SurvivalMs,c.SurvivalRevision);}
SurvivalStoreStatus Advance(SurvivalSnapshot expected,int elapsed,int? hp,out SurvivalWriteResult result,bool alive=true,string login=null)
{
    using var db=new ServerBD("MainDB");
    return SurvivalStore.Advance(db,login??tag,uuid,expected,elapsed,2,2,alive,hp,out result);
}
void Set(int h,int t,int ms,int hp=100)
{
    using var db=new ServerBD("MainDB");
    db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.SurvivalHunger,h).Set(c=>c.SurvivalThirst,t)
        .Set(c=>c.SurvivalMs,ms).Set(c=>c.Health,hp).Update();
}
ItemsData Item()
{
    using var db=new ServerBD("MainDB");
    return db.ItemsData.SingleOrDefault(i=>i.DataId=="char_"+uuid);
}
SurvivalStoreStatus Eat(SurvivalSnapshot expected,ItemsData item,out ItemsData after,string login=null)
{
    using var db=new ServerBD("MainDB");
    return SurvivalStore.Consume(db,login??tag,uuid,expected,item,30,10,10,out _,out after);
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
    Check(State().Hunger==100&&State().Thirst==100&&State().Milliseconds==0&&State().Revision==0,"defaults");
    var initialState=State();
    Check(Advance(initialState,179999,null,out _)==SurvivalStoreStatus.Applied&&State().Milliseconds==179999&&State().Hunger==100,"partial minute durable");
    Check(Advance(initialState,179999,null,out _)==SurvivalStoreStatus.ReloadRequired,"duplicate batch rejected");
    Check(Advance(State(),1,null,out _)==SurvivalStoreStatus.Applied&&State().Hunger==100&&State().Thirst==98&&State().Milliseconds==180000,"reconnect completes exactly one thirst interval");
    Check(Advance(State(),60000,null,out _,login:"not_owner")==SurvivalStoreStatus.Rejected,"foreign actor rejected");
    Check(Advance(State(),120000,null,out _)==SurvivalStoreStatus.Applied&&State().Hunger==98&&State().Thirst==98&&State().Milliseconds==300000,"five minute hunger interval");
    Check(Advance(State(),600000,null,out _)==SurvivalStoreStatus.Applied&&State().Hunger==94&&State().Thirst==90&&State().Milliseconds==0,"15-minute phase wraps both intervals");
    Set(1,1,840000,50);
    var before=State();
    Check(Advance(before,60000,null,out _)==SurvivalStoreStatus.NeedsHealth&&State().Revision==before.Revision,"background cannot apply HP");
    Check(Advance(before,60000,50,out var damaged)==SurvivalStoreStatus.Applied&&damaged.Health==45&&Get().Health==45&&State().Hunger==0&&State().Thirst==0,"both zero deduct five HP atomically");
    using(var db=new ServerBD("MainDB"))
    {
        ulong healthRevision=before.Revision; int savedHealth=100;
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Health,c=>c.SurvivalRevision==healthRevision?savedHealth:c.Health).Update();
        Check(Get().Health==45,"old ordinary save cannot undo newer starvation HP");
        healthRevision=State().Revision; savedHealth=48;
        db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Health,c=>c.SurvivalRevision==healthRevision?savedHealth:c.Health).Update();
        Check(Get().Health==48,"current ordinary save can persist legitimate HP");
    }
    Check(Advance(State(),60000,3,out var lethal)==SurvivalStoreStatus.Applied&&lethal.Health==0&&Get().Health==0,"HP clamps to zero");
    Check(Advance(State(),60000,null,out var dead,alive:false)==SurvivalStoreStatus.Applied&&!dead.Health.HasValue&&Get().Health==0,"dead actor no extra damage");
    Set(10,20,1234);
    using(var db=new ServerBD("MainDB"))
        db.Insert(new ItemsData{DataId="char_"+uuid,Location="inventory",SlotId=0,ItemId=6,ItemCount=2,ItemData=""});
    var food=Item();
    before=State();
    Check(Eat(before,food,out _,login:"not_owner")==SurvivalStoreStatus.Rejected&&Item().ItemCount==2,"foreign consumption rejected");
    var wrong=new ItemsData{AutoId=food.AutoId+1,DataId=food.DataId,Location=food.Location,SlotId=food.SlotId,ItemId=food.ItemId,ItemCount=food.ItemCount,ItemData=food.ItemData};
    Check(Eat(before,wrong,out _)==SurvivalStoreStatus.Rejected,"wrong item identity rejected");
    Check(Eat(before,food,out var remaining)==SurvivalStoreStatus.Applied&&remaining.ItemCount==1&&Item().ItemCount==1&&State().Hunger==40&&State().Thirst==20&&State().Milliseconds==1234,"one food and hunger atomic");
    Check(Eat(before,food,out _)==SurvivalStoreStatus.ReloadRequired&&Item().ItemCount==1,"old receipt replay fails");
    Set(100,100,1234);
    before=State();
    Check(Eat(before,Item(),out remaining)==SurvivalStoreStatus.Applied&&remaining==null&&Item()==null&&State().Hunger==100&&State().Revision==before.Revision+1,"full hunger still consumes exact one");
    using(var db=new ServerBD("MainDB"))
        db.Insert(new ItemsData{DataId="char_"+uuid,Location="inventory",SlotId=0,ItemId=9,ItemCount=2,ItemData=""});
    Set(0,20,0);
    using(var db=new ServerBD("MainDB"))
        db.Execute("CREATE TRIGGER survival_fail_update BEFORE UPDATE ON characters FOR EACH ROW BEGIN IF OLD.uuid="+uuid+" AND NEW.survival_revision<>OLD.survival_revision THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='survival test rollback'; END IF; END");
    before=State();
    bool failed=false;try{Eat(before,Item(),out _);}catch(Exception){failed=true;}
    Check(failed&&Item().ItemCount==2&&State().Revision==before.Revision&&State().Thirst==20,"DB food transaction rolls back");
    failed=false;try{Advance(before,60000,100,out _);}catch(Exception){failed=true;}
    Check(failed&&State().Revision==before.Revision&&Get().Health==100&&State().Hunger==0&&State().Thirst==20,"DB starvation HP and needs transaction rolls back");
    using(var db=new ServerBD("MainDB"))db.Execute("DROP TRIGGER survival_fail_update");
    Check(Eat(before,Item(),out _)==SurvivalStoreStatus.Applied&&Item().ItemCount==1&&State().Thirst==30&&State().Hunger==0,"valid soda restores thirst only");
    using(var db=new ServerBD("MainDB"))db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.SurvivalRevision,ulong.MaxValue).Update();
    Check(Eat(State(),Item(),out _)==SurvivalStoreStatus.ReloadRequired&&Item().ItemCount==1,"revision ceiling does not consume item");
    Check(Advance(State(),1,null,out _)==SurvivalStoreStatus.ReloadRequired,"revision ceiling does not advance");
    Console.WriteLine($"{checks} survival database checks passed.");
}
finally
{
    using var db=new ServerBD("MainDB");
    db.Execute("DROP TRIGGER IF EXISTS survival_fail_update");
    db.ItemsData.Where(i=>i.DataId=="char_"+uuid).Delete();
    db.Accounts.Where(a=>a.Login==tag).Delete();
    db.Characters.Where(c=>c.Uuid==uuid).Delete();
}
