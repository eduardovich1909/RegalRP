using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var now=DateTime.UtcNow;
var cfg=new PublicSafeConfig{Id=900002,Min=9000,Max=12000,Multiplier=1,Pos="{\"x\":1,\"y\":2,\"z\":3}",Rotation=90,Address="Test loot"};
var round=new PublicSafeRoundQuote{Operation=Guid.NewGuid().ToString("N"),ConfigHash=PublicSafeStore.ConfigHash(cfg),SafeId=cfg.Id,Initial=10000,Remaining=120,Revision=4,Created=now,OpenUntil=now.AddHours(3)};
var q=new PublicSafeLootSnapshot{Actor=7,Login="test",Name="Test_User",Config=cfg,Round=round};
ItemsData Row(int id,short type,string data,short slot=8,string loc="accessories",int actor=7)
 =>new ItemsData{AutoId=id,DataId="char_"+actor,Location=loc,SlotId=slot,ItemId=type,ItemCount=1,ItemData=data};
Check(PublicSafeLootStore.TryPlan(q,Array.Empty<ItemsData>(),out var plan)&&plan.Amount==120&&plan.BagBefore==0&&plan.BagAfter==120&&plan.RemainingAfter==0&&plan.RevisionAfter==5,"new bag takes exact finite remaining");
q.Equipped=Row(1,12,"9990");
Check(PublicSafeLootStore.TryPlan(q,new[]{q.Equipped},out plan)&&plan.Amount==10&&plan.BagAfter==10000&&plan.RemainingAfter==110&&plan.Bag.After.AutoId==1,"existing bag partial claim retains identity");
q.Equipped.ItemData="10000";Check(!PublicSafeLootStore.TryPlan(q,new[]{q.Equipped},out _),"full bag rejects");
q.Equipped.ItemData="10001";Check(!PublicSafeLootStore.TryPlan(q,new[]{q.Equipped},out _),"over-cap data rejects");
q.Equipped=Row(2,15,"");Check(!PublicSafeLootStore.TryPlan(q,new[]{q.Equipped},out _),"drill bag cannot be replaced");
q.Equipped=Row(3,-5,"1_2_True");
Check(PublicSafeLootStore.TryPlan(q,new[]{q.Equipped},out plan)&&plan.Moved.After.AutoId==3&&plan.Moved.After.Location=="inventory"&&plan.Bag.After.AutoId==0,"ordinary backpack keeps SQL identity");
var full=Enumerable.Range(0,100).Select(i=>Row(i+100,1,"",(short)i,"inventory")).ToArray();
Check(!PublicSafeLootStore.TryPlan(q,full.Append(q.Equipped).ToArray(),out _),"original full inventory refuses new bag");
q.Equipped=null;Check(!PublicSafeLootStore.TryPlan(q,full,out _),"original full inventory even empty accessory rejects new bag");
q.Equipped=Row(4,12,"100");
Check(PublicSafeLootStore.TryPlan(q,full.Append(q.Equipped).ToArray(),out plan)&&plan.BagAfter==220,"existing bag update permits full inventory");
q.Equipped=null;Check(!PublicSafeLootStore.TryPlan(q,new[]{Row(5,12,"100",1,"inventory")},out _),"another owned cash bag blocks new bag");
round.Revision=ulong.MaxValue;Check(!PublicSafeLootStore.TryPlan(q,Array.Empty<ItemsData>(),out _),"revision overflow rejected");round.Revision=4;
round.Revision=(ulong)(round.Initial-round.Remaining+1);Check(!PublicSafeLootStore.TryPlan(q,Array.Empty<ItemsData>(),out _),"impossible revision cannot exceed previously claimed positive quantity");round.Revision=4;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var connection=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
connection.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(connection.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{connection});
using var db=new ServerBD("MainDB");
string tag="PL"+Guid.NewGuid().ToString("N")[..6];
(int Id,string Login,string Name) Actor(string suffix)
{
    string first=tag+suffix,login=first+"user",name=first+"_User";
    db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",first));
    int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
    db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=first,Ip="127.0.0.1",Socialclub=first,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
    return (actor,login,name);
}
var a=Actor("A");var b=Actor("B");
string owner="char_"+a.Id;
ItemsData[] Scope(int actor)=>db.ItemsData.Where(x=>x.DataId=="char_"+actor).ToArray();
var oldBag=Row(0,-5,"1_2_True",8,"accessories",a.Id);oldBag.AutoId=db.InsertWithInt32Identity(oldBag);
var nested=new ItemsData{DataId="backpack_"+oldBag.AutoId,Location="backpack",SlotId=0,ItemId=1,ItemCount=3,ItemData=""};
nested.AutoId=db.InsertWithInt32Identity(nested);
var unrelated=Row(0,1,"",0,"inventory",a.Id);unrelated.AutoId=db.InsertWithInt32Identity(unrelated);
var created=new DateTime(now.Ticks-now.Ticks%TimeSpan.TicksPerSecond);
var open=new SafeAttemptReceipt{Operation=Guid.NewGuid().ToString("N"),SafeId=cfg.Id,Actor=a.Id,Login=a.Login,Name=a.Name,FractionId=1,
 ConfigHash=PublicSafeStore.ConfigHash(cfg),SourceSqlId=900001,SourceBefore=1,SourceAfter=0,SourceData="",Opened=true,Loot=12000,Remaining=12000,Revision=0,
 OpenUntil=created.AddHours(3),Closed=false,Published=true,Created=created,ScopeBefore=new string('a',64),ScopeAfter=new string('b',64)};
PublicSafeLootSnapshot Quote((int Id,string Login,string Name) actor,SafeAttemptReceipt r,ItemsData equipped)
 =>new PublicSafeLootSnapshot{Actor=actor.Id,Login=actor.Login,Name=actor.Name,Config=cfg.Copy(),Round=PublicSafeRoundQuote.From(r),Equipped=equipped};
SafeAttemptReceipt ReadRound()=>db.GetTable<SafeAttemptReceipt>().Single(x=>x.Operation==open.Operation);
try
{
 Check(PublicSafeStore.CreateConfig(db,cfg),"stable persisted safe fixture");
 // Simulate historical A1 row inserted with remaining omitted: migration default must not recreate initial loot.
 var historical=Guid.NewGuid().ToString("N");
 db.Execute("INSERT INTO public_safe_attempts(operation,safe_id,actor,login,name,fraction_id,config_hash,source_sql_id,source_before,source_after,source_data,opened,loot,open_until,closed,scope_before,scope_after,published,created) VALUES(@op,@id,@actor,@login,@name,1,@hash,900002,1,0,'',1,12000,@until,0,@before,@after,1,@created)",
 new DataParameter("op",historical),new DataParameter("id",cfg.Id),new DataParameter("actor",a.Id),new DataParameter("login",a.Login),new DataParameter("name",a.Name),new DataParameter("hash",open.ConfigHash),new DataParameter("until",created.AddHours(3)),new DataParameter("before",open.ScopeBefore),new DataParameter("after",open.ScopeAfter),new DataParameter("created",created));
 var legacy=db.GetTable<SafeAttemptReceipt>().Single(x=>x.Operation==historical);
 Check(legacy.Remaining==0&&legacy.Revision==0&&PublicSafeLootStore.Claim(db,Quote(a,legacy,oldBag),Guid.NewGuid(),Scope(a.Id),now)==null,"historical A1 open row cannot recreate already consumed contents");
 Check(PublicSafeStore.CloseRound(db,legacy,now,true),"legacy historical round cleanup");
 db.Insert(open);
 q=Quote(a,open,oldBag);
 var before=Scope(a.Id);
 var invalid=q.Copy();invalid.Login="wrong";Check(PublicSafeLootStore.Claim(db,invalid,Guid.NewGuid(),before,now)==null,"wrong persisted account rejects public loot");
 invalid=q.Copy();invalid.Round.Revision++;Check(PublicSafeLootStore.Claim(db,invalid,Guid.NewGuid(),before,now)==null,"stale counter revision rejects");
 invalid=q.Copy();invalid.Config.Address="different";Check(PublicSafeLootStore.Claim(db,invalid,Guid.NewGuid(),before,now)==null,"wrong exact persisted safe config rejects");
 Check(PublicSafeLootStore.Claim(db,q,Guid.NewGuid(),before,open.OpenUntil)==null,"expired round rejects");
 db.ItemsData.Where(x=>x.AutoId==oldBag.AutoId).Set(x=>x.ItemData,"2_2_True").Update();
 Check(PublicSafeLootStore.Claim(db,q,Guid.NewGuid(),before,now)==null,"stale equipped backpack data rejects");
 db.ItemsData.Where(x=>x.AutoId==oldBag.AutoId).Set(x=>x.ItemData,"1_2_True").Update();
 db.Execute("CREATE TRIGGER public_loot_test_rollback BEFORE INSERT ON public_safe_loot_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='forced rollback'");
 bool fault=false;try{PublicSafeLootStore.Claim(db,q,Guid.NewGuid(),before,now);}catch{fault=true;}finally{db.Execute("DROP TRIGGER public_loot_test_rollback");}
 Check(fault&&ReadRound().Remaining==12000&&ReadRound().Revision==0&&FactionResourceTransferStore.EqualScope(before,Scope(a.Id)),"receipt failure rolls back bag, move and source counter");
 var first=PublicSafeLootStore.Claim(db,q,Guid.NewGuid(),before,now);
 Check(first!=null&&first.Receipt.Amount==10000&&ReadRound().Remaining==2000&&ReadRound().Revision==1&&
    first.Plan.Moved.After.AutoId==oldBag.AutoId&&db.ItemsData.Single(x=>x.AutoId==oldBag.AutoId).Location=="inventory"&&
    db.ItemsData.Single(x=>x.AutoId==nested.AutoId).DataId=="backpack_"+oldBag.AutoId,"atomic initial bag issue, exact remaining and nested ordinary bag preserved");
 Check(PublicSafeLootStore.Reconcile(db,first.Receipt),"exact pending recovery without regrant");
 var groundPosition=new GroundPosition(1,2,3,0,0,0,0);
 Check(GroundDropStore.Drop(db,a.Id,a.Login,a.Name,Guid.NewGuid(),unrelated,1,Scope(a.Id),groundPosition,groundPosition,now)==null,"pending safe grant blocks reverse ordinary ground mutation for same actor");
 var pendingBag=Scope(a.Id).Single(x=>x.Location=="accessories"&&x.SlotId==8);
 var redeemPending=new BagRedemptionSnapshot{Actor=a.Id,Login=a.Login,Name=a.Name,Source=pendingBag,Cash=1000,Earned=0};
 Check(VirtualBagStore.Settle(db,redeemPending,Guid.NewGuid(),Scope(a.Id),now,out _)==BagRedemptionStatus.Rejected,"pending safe grant blocks reverse virtual bag redemption");
 Check(PublicSafeLootStore.Claim(db,Quote(b,ReadRound(),null),Guid.NewGuid(),Scope(b.Id),now)==null,"pending same safe blocks another claim");
 Check(!PublicSafeStore.CloseRound(db,ReadRound(),now,true)&&!PublicSafeStore.RemoveConfig(db,cfg),"pending claim prevents normal close/admin deletion");
 string hash=first.Receipt.ScopeAfter;first.Receipt.ScopeAfter=new string('c',64);Check(!PublicSafeLootStore.MarkPublished(db,first.Receipt),"mutated receipt rejects ack");first.Receipt.ScopeAfter=hash;
 Check(PublicSafeLootStore.MarkPublished(db,first.Receipt)&&!PublicSafeLootStore.MarkPublished(db,first.Receipt),"exact one-time acknowledgement");
 Check(PublicSafeLootStore.Claim(db,q,Guid.ParseExact(first.Receipt.Operation,"N"),before,now)==null,"old scope/epoch replay does not mint");
 // A different public actor is legal without needing gang role or a mask.
 var bGroundItem=Row(0,1,"",0,"inventory",b.Id);bGroundItem.AutoId=db.InsertWithInt32Identity(bGroundItem);
 var ground=GroundDropStore.Drop(db,b.Id,b.Login,b.Name,Guid.NewGuid(),bGroundItem,1,Scope(b.Id),groundPosition,groundPosition,now);
 Check(ground!=null&&PublicSafeLootStore.Claim(db,Quote(b,ReadRound(),null),Guid.NewGuid(),Scope(b.Id),now)==null,"pending ordinary ground actor blocks safe claim");
 Check(GroundDropStore.MarkPublished(db,ground.Receipt),"ground fixture acknowledgement");
 var expiredGround=GroundDropStore.Expire(db,Guid.NewGuid(),ground.Ground,ground.Item,now,true);
 Check(expiredGround!=null&&GroundDropStore.MarkPublished(db,expiredGround),"ground fixture cleanup");
 db.GetTable<GroundDropReceipt>().Where(x=>x.Operation==expiredGround.Operation||x.Operation==ground.Receipt.Operation).Delete();
 var firstRedeemBag=Row(0,12,"100",8,"accessories",b.Id);firstRedeemBag.AutoId=db.InsertWithInt32Identity(firstRedeemBag);
 var pendingRedeem=new BagRedemptionSnapshot{Actor=b.Id,Login=b.Login,Name=b.Name,Source=firstRedeemBag,Cash=1000,Earned=0};
 Check(VirtualBagStore.Settle(db,pendingRedeem,Guid.NewGuid(),Scope(b.Id),now,out var redeemReceipt)==BagRedemptionStatus.Applied&&
    PublicSafeLootStore.Claim(db,Quote(b,ReadRound(),null),Guid.NewGuid(),Scope(b.Id),now)==null,"pending B1 redemption actor blocks safe claim");
 Check(VirtualBagStore.MarkPublished(db,redeemReceipt),"B1 fixture acknowledgement");
 db.GetTable<BagRedemptionReceipt>().Where(x=>x.Operation==redeemReceipt.Operation).Delete();
 for(short slot=0;slot<100;slot++)db.InsertWithInt32Identity(Row(0,1,"",slot,"inventory",b.Id));
 var secondBag=Row(0,12,"9000",8,"accessories",b.Id);secondBag.AutoId=db.InsertWithInt32Identity(secondBag);
 var current=ReadRound();var q2=Quote(b,current,secondBag);
 var second=PublicSafeLootStore.Claim(db,q2,Guid.NewGuid(),Scope(b.Id),now);
 Check(second!=null&&second.Receipt.Amount==1000&&second.Receipt.BagAfter==10000&&second.Plan.Bag.After.AutoId==secondBag.AutoId&&ReadRound().Remaining==1000&&Scope(b.Id).Count(x=>x.Location=="inventory")==100,"public actor full inventory partial fill uses exact existing bag ID");
 Check(PublicSafeLootStore.MarkPublished(db,second.Receipt),"partial fill acknowledgement");
 // Use two actors with remaining capacity; the same round/counter can be debited only once.
 db.ItemsData.Where(x=>x.AutoId==first.Receipt.BagSqlId).Set(x=>x.ItemData,"9000").Update();
 db.ItemsData.Where(x=>x.AutoId==secondBag.AutoId).Set(x=>x.ItemData,"9000").Update();
 current=ReadRound();var sa=Scope(a.Id);var sb=Scope(b.Id);
 var qa=Quote(a,current,sa.Single(x=>x.SlotId==8&&x.Location=="accessories"));
 var qb=Quote(b,current,sb.Single(x=>x.SlotId==8&&x.Location=="accessories"));
 PublicSafeLootResult Attempt(PublicSafeLootSnapshot quote,ItemsData[] rows)
 {
    try{using var local=new ServerBD("MainDB");return PublicSafeLootStore.Claim(local,quote,Guid.NewGuid(),rows,now);}
    catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1205||e.Number==1213){return null;}
 }
 var tasks=new[]{Task.Run(()=>Attempt(qa,sa)),Task.Run(()=>Attempt(qb,sb))};Task.WaitAll(tasks);var wins=tasks.Select(t=>t.Result).Where(x=>x!=null).ToArray();
 Check(wins.Length==1&&wins[0].Receipt.Amount==1000&&ReadRound().Remaining==0&&ReadRound().Revision==3&&db.ItemsData.Where(x=>x.AutoId==first.Receipt.BagSqlId||x.AutoId==secondBag.AutoId).ToArray().Sum(x=>int.Parse(x.ItemData))==19000,"concurrent distinct actors conserve exact remaining, no negative/duplicate grant");
 Check(PublicSafeLootStore.Reconcile(db,wins[0].Receipt)&&PublicSafeLootStore.MarkPublished(db,wins[0].Receipt),"winner recovery and acknowledgement");
 Check(PublicSafeStore.CloseRound(db,ReadRound(),now,true)&&ReadRound().Closed&&ReadRound().Remaining==0&&ReadRound().Revision==4,"normal restart cleanup discards remaining with exact revision");
 Check(PublicSafeLootStore.Claim(db,qa,Guid.NewGuid(),sa,now)==null&&PublicSafeStore.RemoveConfig(db,cfg),"closed epoch cannot mint and exact admin removal works");
}
finally
{
 db.GetTable<SafeLootReceipt>().Where(x=>x.SafeId==cfg.Id).Delete();db.GetTable<SafeAttemptReceipt>().Where(x=>x.SafeId==cfg.Id).Delete();db.Safes.Where(x=>x.Id==cfg.Id).Delete();
 db.ItemsData.Where(x=>x.AutoId==nested.AutoId).Delete();
 foreach(var actor in new[]{a,b}){db.ItemsData.Where(x=>x.DataId=="char_"+actor.Id).Delete();db.Accounts.Where(x=>x.Login==actor.Login).Delete();db.Characters.Where(x=>x.Uuid==actor.Id).Delete();}
}
Console.WriteLine($"{checks} public safe loot checks passed.");
