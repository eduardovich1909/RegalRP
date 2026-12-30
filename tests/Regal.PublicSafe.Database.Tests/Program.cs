using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var now=DateTime.UtcNow;
var cfg=new PublicSafeConfig{Id=900001,Min=9000,Max=12000,Multiplier=1,Pos="{\"x\":1,\"y\":2,\"z\":3}",Rotation=90,Address="Test safe"};
var auth=new FuelAuthoritySnapshot{Uuid=7,Login="test",Name="Test_User",FractionId=1,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",Lock="[]",RankAccess="{\"1\":[],\"2\":[]}",Departments="{}",Joined=now};
var q=new SafeAttemptSnapshot{Config=cfg,Authority=auth,Mask=true,Partner=true,Source=new ItemsData{AutoId=12,DataId="char_7",Location="inventory",SlotId=0,ItemId=11,ItemCount=4,ItemData=""}};
Check(PublicSafeStore.TryRange(cfg,out int min,out int max)&&min==9000&&max==12000,"original configured virtual range");
Check(PublicSafeStore.TryLootAmount(20,9990,out int take,out int after)&&take==10&&after==10000,"legacy claim bounded by remaining and bag capacity");
Check(PublicSafeStore.TryLootAmount(3,0,out take,out after)&&take==3&&after==3,"new bag takes only remaining");
Check(!PublicSafeStore.TryLootAmount(100,10001,out _,out _)&&!PublicSafeStore.TryLootAmount(100,-1,out _,out _)&&!PublicSafeStore.TryLootAmount(-1,0,out _,out _),"invalid legacy bag data cannot increase finite counter");
cfg.Multiplier=int.MaxValue;Check(!PublicSafeStore.TryRange(cfg,out _,out _),"scaled overflow rejected");cfg.Multiplier=1;
Check(PublicSafeStore.Valid(q)&&PublicSafeStore.GangOrBiker(16)&&!PublicSafeStore.GangOrBiker(10),"only original gang/biker authority");
q.Partner=false;Check(!PublicSafeStore.Valid(q),"partner required");q.Partner=true;
q.Mask=false;Check(!PublicSafeStore.Valid(q),"mask required");q.Mask=true;
var p=new object();var a=new object();var c=new object();var s=new object();var m=new object();var f=new object();var safe=new object();var shape=new object();
SafeDialAttempt Issue()=>SafeDialAttempt.Issue(q,new[]{0,180,360},p,a,c,s,m,f,safe,shape,now);
var d=Issue();var t=d.Token;
Check(d.Matches(q,p,a,c,s,m,f,safe,shape,now)&&!d.Matches(q,p,a,c,s,m,f,safe,new object(),now),"exact registered shape and actor");
Check(!d.Matches(q,p,a,c,new object(),m,f,safe,shape,now),"replacement session cannot act");
Check(d.Step(Guid.NewGuid(),0,now)==SafeDialResult.Invalid&&d.Token==t,"wrong token inert");
Check(d.Step(t,0,now)==SafeDialResult.Next&&d.Stage==1&&d.Token!=t&&d.Step(t,0,now)==SafeDialResult.Invalid,"first stage one-use token");
Check(d.Step(d.Token,180,now)==SafeDialResult.Next&&d.Stage==2,"second stage");
Check(d.Step(d.Token,360,now)==SafeDialResult.Completed&&d.Finished&&d.Step(t,360,now)==SafeDialResult.Invalid,"terminal success is immutable, no refill");
d=Issue();Check(d.Step(d.Token,1,now)==SafeDialResult.Failed&&d.Finished,"incorrect actual angle ends attempt");
d=Issue();Check(d.Step(d.Token,0,now.AddMinutes(5))==SafeDialResult.Invalid,"expired stage rejects");
Check(d.Cancel()&&d.Finished&&!d.Cancel(),"cancel one-shot");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var connection=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
connection.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(connection.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{connection});
using var db=new ServerBD("MainDB");
string tag="PS"+Guid.NewGuid().ToString("N")[..6],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
auth.Uuid=actor;auth.Login=login;auth.Name=name;auth.Joined=now;
var old=db.Fractions.Single(f=>f.Id==1);var oldRanks=db.Fractionranks.Where(r=>r.Fraction==1).ToArray();
db.Fractions.Where(f=>f.Id==1).Set(f=>f.Departments,"{}").Update();db.Fractionranks.Where(r=>r.Fraction==1).Delete();
db.Insert(new Fractionranks{Fraction=1,Rank=1,Name="Member",Access="[]"});db.Insert(new Fractionranks{Fraction=1,Rank=2,Name="Leader",Access="[]"});
db.Insert(new Fracranks{Uuid=actor,Name=name,Id=1,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
int actor2=0;string login2=tag+"second",name2=tag+"B_User";
string owner="char_"+actor;q.Source=new ItemsData{DataId=owner,Location="inventory",SlotId=0,ItemId=11,ItemCount=4,ItemData=""};
q.Source.AutoId=db.InsertWithInt32Identity(q.Source);
ItemsData[] Scope()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
SafeAttemptReceipt Settle(Guid op,bool opened=true,int loot=10000)=>PublicSafeStore.Settle(db,q,op,Scope(),opened,loot,now);
try
{
 Check(PublicSafeStore.CreateConfig(db,cfg)&&db.Safes.Single(x=>x.Id==cfg.Id).Pos==cfg.Pos&&!PublicSafeStore.CreateConfig(db,cfg),"explicit persisted admin safe ID, duplicate rejected");
 var staleCfg=cfg.Copy();staleCfg.Address="different";Check(!PublicSafeStore.RemoveConfig(db,staleCfg),"stale admin config cannot delete another row");
 q.Config=staleCfg;Check(Settle(Guid.NewGuid())==null,"stale persisted config rejects attempt");q.Config=cfg;
 db.Fracranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,1).Update();Check(Settle(Guid.NewGuid())==null,"stale persisted role rejects");db.Fracranks.Where(x=>x.Uuid==actor).Set(x=>x.Rank,2).Update();
 Check(Settle(Guid.NewGuid(),true,12000)==null&&Settle(Guid.NewGuid(),false,1)==null,"no client or invalid range can mint");
 var before=Scope();
 db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemCount,3).Update();
 Check(PublicSafeStore.Settle(db,q,Guid.NewGuid(),before,true,10000,now)==null,"stale exact lockpick count rejected");db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemCount,4).Update();
 var op=Guid.NewGuid();
 db.Execute("CREATE TRIGGER public_safe_test_rollback BEFORE INSERT ON public_safe_attempts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test rollback'");
 bool fault=false;try{Settle(op);}catch{fault=true;}finally{db.Execute("DROP TRIGGER public_safe_test_rollback");}
 Check(fault&&Scope().Single().ItemCount==4&&!db.GetTable<SafeAttemptReceipt>().Any(x=>x.Operation==op.ToString("N")),"failed receipt rolls back lockpick consumption");
 var raceScope=Scope();
 SafeAttemptReceipt Attempt()
 {
    try{using var local=new ServerBD("MainDB");return PublicSafeStore.Settle(local,q,Guid.NewGuid(),raceScope,true,10000,now);}
    catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1213||e.Number==1205){return null;}
 }
 var tasks=new[]{Task.Run(Attempt),Task.Run(Attempt)};Task.WaitAll(tasks);var opened=tasks.Select(t=>t.Result).Where(r=>r!=null).ToArray();
 Check(opened.Length==1&&Scope().Single().ItemCount==3&&opened[0].Loot==10000&&opened[0].Remaining==10000&&opened[0].Revision==0&&opened[0].OpenUntil>now.AddHours(2),"concurrent completion opens one finite round and consumes one pick");
 var r=opened[0];
 Check(PublicSafeStore.Reconcile(db,r)&&!PublicSafeStore.RemoveConfig(db,cfg),"pending exact receipt reconciles and blocks destructive admin action");
 db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemCount,2).Update();
 Check(!PublicSafeStore.Reconcile(db,r),"changed actor item snapshot prevents startup acknowledgement");db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemCount,3).Update();
 int oldLoot=r.Loot;r.Loot++;Check(!PublicSafeStore.MarkPublished(db,r),"forged receipt loot rejects ACK");r.Loot=oldLoot;
 Check(PublicSafeStore.MarkPublished(db,r)&&!PublicSafeStore.MarkPublished(db,r),"exact publication once");
 q.Source=Scope().Single();Check(Settle(Guid.NewGuid())==null&&Scope().Single().ItemCount==3,"open safe cannot refill even with a new operation");
 Check(!PublicSafeStore.CloseRound(db,r,now)&&PublicSafeStore.CloseRound(db,r,r.OpenUntil),"original duration, exact close");
    var closedRound=db.GetTable<SafeAttemptReceipt>().Single(x=>x.Operation==r.Operation);
    Check(closedRound.Closed&&closedRound.Loot==10000&&closedRound.Remaining==0&&closedRound.Revision==1,"close discards remaining without rewriting immutable initial loot");
 Check(Settle(Guid.ParseExact(r.Operation,"N"))==null,"old completed operation cannot reopen after close");
 var fail=Settle(Guid.NewGuid(),false,0);Check(fail!=null&&!fail.Opened&&fail.Closed&&Scope().Single().ItemCount==2&&PublicSafeStore.MarkPublished(db,fail),"failed stage consumes one exact lockpick, no loot");
 q.Source=Scope().Single();
 for(short slot=1;slot<100;slot++)db.InsertWithInt32Identity(new ItemsData{DataId=owner,Location="inventory",SlotId=slot,ItemId=1,ItemCount=1,ItemData=""});
 db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",tag+"B"));
 actor2=db.Execute<int>("SELECT LAST_INSERT_ID()");
 db.Insert(new Accounts{Login=login2,Email=login2+"@example.invalid",Password="test",Hwid=tag+"B",Ip="127.0.0.1",Socialclub=tag+"B",Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor2,Character2=-1,Character3=-2,Characters=$"[{actor2},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
 db.Insert(new Fracranks{Uuid=actor2,Name=name2,Id=1,Rank=2,DepartmentId=0,DepartmentRank=0,Access="[]",@lock="[]",Date=now,Avatar="",LastLoginDate=now,Time="{}",Tasks="[]"});
 var source2=new ItemsData{DataId="char_"+actor2,Location="inventory",SlotId=0,ItemId=11,ItemCount=2,ItemData=""};source2.AutoId=db.InsertWithInt32Identity(source2);
 var auth2=FuelLimitIntent.Copy(auth);auth2.Uuid=actor2;auth2.Login=login2;auth2.Name=name2;
 var q2=new SafeAttemptSnapshot{Config=cfg.Copy(),Authority=auth2,Source=source2,Mask=true,Partner=true};
 var scope1=Scope();var scope2=db.ItemsData.Where(x=>x.DataId=="char_"+actor2).ToArray();
 SafeAttemptReceipt TryOpen(SafeAttemptSnapshot quote,ItemsData[] rows)
 {
    try{using var local=new ServerBD("MainDB");return PublicSafeStore.Settle(local,quote,Guid.NewGuid(),rows,true,9500,now);}
    catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1205||e.Number==1213){return null;}
 }
 var competing=new[]{Task.Run(()=>TryOpen(q,scope1)),Task.Run(()=>TryOpen(q2,scope2))};Task.WaitAll(competing);
 var winners=competing.Select(t=>t.Result).Where(v=>v!=null).ToArray();
 Check(winners.Length==1&&db.ItemsData.Where(x=>(x.DataId==owner||x.DataId=="char_"+actor2)&&x.ItemId==11).Sum(x=>x.ItemCount)==3&&Scope().Length==100,
    "two distinct actors cannot open same epoch; full inventory does not lose unrelated slots");
 var next=winners.Single();
 Check(PublicSafeStore.MarkPublished(db,next)&&PublicSafeStore.CloseRound(db,next,now,true),"normal restart exact cleanup does not recreate loot");
 Check(PublicSafeStore.RemoveConfig(db,cfg)&&!db.Safes.Any(x=>x.Id==cfg.Id),"admin removes exact persisted safe only");
}
finally
{
 db.GetTable<SafeAttemptReceipt>().Where(x=>x.Actor==actor||actor2>0&&x.Actor==actor2).Delete();db.Safes.Where(x=>x.Id==cfg.Id).Delete();
 db.Fracranks.Where(x=>x.Uuid==actor).Delete();db.Fractionranks.Where(x=>x.Fraction==1).Delete();foreach(var rank in oldRanks)db.Insert(rank);
 db.Fractions.Where(x=>x.Id==1).Set(x=>x.Departments,old.Departments).Update();
 db.ItemsData.Where(x=>x.DataId==owner).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();
 if(actor2>0){db.Fracranks.Where(x=>x.Uuid==actor2).Delete();db.ItemsData.Where(x=>x.DataId=="char_"+actor2).Delete();db.Accounts.Where(x=>x.Login==login2).Delete();db.Characters.Where(x=>x.Uuid==actor2).Delete();}
}
Console.WriteLine($"{checks} public safe checks passed.");
