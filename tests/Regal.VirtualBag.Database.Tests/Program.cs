using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
Check(VirtualBagStore.TryValue("10000",out int value,out int payout)&&value==10000&&payout==9700,"original 97 percent full bag");
Check(VirtualBagStore.TryValue("101",out _,out payout)&&payout==97&&VirtualBagStore.TryValue("1",out _,out payout)&&payout==0,"original floor for small values");
foreach(string wrong in new[]{null,"","0","-1","+1","01"," 1","1 ","1.0","10001","999999999999999999"})Check(!VirtualBagStore.TryValue(wrong,out _,out _),"invalid noncanonical bag value rejected");
Check(!VirtualBagStore.TryBalance(int.MaxValue,0,1,out _,out _)&&!VirtualBagStore.TryBalance(1,ulong.MaxValue,1,out _,out _),"cash and earned overflow reject");
var now=DateTime.UtcNow;
var q=new BagRedemptionSnapshot{Actor=7,Login="test",Name="Test_User",Cash=10,Earned=20,Source=new ItemsData{AutoId=12,DataId="char_7",Location="accessories",SlotId=8,ItemId=12,ItemCount=1,ItemData="100"}};
var p=new object();var a=new object();var c=new object();var s=new object();var x=new object();
var menus=new BagRedemptionIntentStore();var menu=menus.Issue(q,p,a,c,s,x,now);
Check(menu!=null&&menu.Matches(q,p,a,c,s,x,now),"menu exact source/actor/location binding");
Check(!menu.Matches(q,p,a,c,s,new object(),now),"replacement shape cannot reuse menu");
q.Source.ItemData="101";Check(!menu.Matches(q,p,a,c,s,x,now),"stale exact item data rejects");q.Source.ItemData="100";
q.Cash++;Check(!menu.Matches(q,p,a,c,s,x,now),"cash baseline changes invalidate quote");q.Cash--;
Check(menus.Take(q.Actor,menu.Token,p,a,c,new object(),now)==null&&menus.Take(q.Actor,menu.Token,p,a,c,s,now)==menu&&menus.Take(q.Actor,menu.Token,p,a,c,s,now)==null,"session and one-use menu");
menu=menus.Issue(q,p,a,c,s,x,now);Check(menus.Take(q.Actor,menu.Token,p,a,c,s,now.AddMinutes(2))==null,"expired menu cannot redeem");
q.Source.SlotId=7;Check(!VirtualBagStore.Valid(q),"wrong accessory slot rejects");q.Source.SlotId=8;
q.Source.ItemId=15;Check(!VirtualBagStore.Valid(q),"drill bag cannot redeem as cash");q.Source.ItemId=12;
q.Source.ItemCount=2;Check(!VirtualBagStore.Valid(q),"non-singleton bag rejected");q.Source.ItemCount=1;
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");
string tag="VB"+Guid.NewGuid().ToString("N")[..6],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,5,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
string owner="char_"+actor;
ItemsData[] Scope()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
Characters CharacterRow()=>db.Characters.Single(x=>x.Uuid==actor);
ItemsData Bag(string data)
{
    var row=new ItemsData{DataId=owner,Location="accessories",SlotId=8,ItemId=12,ItemCount=1,ItemData=data};
    row.AutoId=db.InsertWithInt32Identity(row);return row;
}
q=new BagRedemptionSnapshot{Actor=actor,Login=login,Name=name,Cash=1000,Earned=20,Source=Bag("1000")};
db.InsertWithInt32Identity(new ItemsData{DataId=owner,Location="inventory",SlotId=0,ItemId=1,ItemCount=1,ItemData=""});
BagRedemptionStatus Settle(Guid op,out BagRedemptionReceipt r)=>VirtualBagStore.Settle(db,q,op,Scope(),now,out r);
try
{
    string correct=q.Login;q.Login="wrong";Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.Rejected,"wrong persisted account rejects");q.Login=correct;
    q.Name="Wrong_Name";Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.Rejected,"wrong character name rejects");q.Name=name;
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Demorgan,1).Update();Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.Rejected,"persisted jail state rejects");
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Demorgan,0).Update();
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Money,999).Update();Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.ReloadRequired,"stale wallet rejects");
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Money,1000).Set(x=>x.Earnedmoney,21UL).Update();
    Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.ReloadRequired,"newer persisted earned counter rejects");
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Earnedmoney,5UL).Update();
    var captured=Scope();
    db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemData,"1001").Update();
    Check(VirtualBagStore.Settle(db,q,Guid.NewGuid(),captured,now,out _)==BagRedemptionStatus.Rejected,"stale persisted bag value rejects");
    db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId).Set(x=>x.ItemData,"1000").Update();
    var pendingStock=new FactionStockMoneyReceipt{Operation=Guid.NewGuid().ToString("N"),Actor=actor,FractionId=1,Direction=1,Amount=1,CashBefore=999,CashAfter=1000,EarnedBefore=4,EarnedAfter=5,DbEarnedBefore=4,TreasuryBefore=1,TreasuryAfter=0,Created=now,Published=false};
    db.Insert(pendingStock);
    BagRedemptionStatus pendingStatus;
    try{pendingStatus=Settle(Guid.NewGuid(),out _);}
    finally{db.GetTable<FactionStockMoneyReceipt>().Where(x=>x.Operation==pendingStock.Operation).Delete();}
    Check(pendingStatus==BagRedemptionStatus.Rejected&&CharacterRow().Money==1000,"other pending exact actor cash receipt rejects redemption");
    var op=Guid.NewGuid();
    db.Execute("CREATE TRIGGER virtual_bag_test_rollback BEFORE INSERT ON virtual_bag_redemptions FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test rollback'");
    bool failed=false;try{Settle(op,out _);}catch{failed=true;}finally{db.Execute("DROP TRIGGER virtual_bag_test_rollback");}
    Check(failed&&CharacterRow().Money==1000&&CharacterRow().Earnedmoney==5&&db.ItemsData.Any(x=>x.AutoId==q.Source.AutoId),"receipt failure rolls back bag and cash/earned together");
    Check(Settle(op,out var receipt)==BagRedemptionStatus.Applied&&receipt.Payout==970&&receipt.CashAfter==1970&&receipt.DbEarnedBefore==5&&receipt.EarnedAfter==990&&
        CharacterRow().Money==1970&&CharacterRow().Earnedmoney==990&&!db.ItemsData.Any(x=>x.AutoId==q.Source.AutoId)&&Scope().Length==1,"exact virtual redemption consumes bag and credits original rate once");
    Check(VirtualBagStore.Reconcile(db,receipt),"exact persisted startup recovery");
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Money,1971).Update();Check(!VirtualBagStore.Reconcile(db,receipt),"startup mismatch rejects rather than replaying money");
    db.Characters.Where(x=>x.Uuid==actor).Set(x=>x.Money,1970).Update();
    string h=receipt.ScopeAfter;receipt.ScopeAfter=new string('a',64);
    Check(!VirtualBagStore.MarkPublished(db,receipt),"mutated pending receipt not acknowledged");receipt.ScopeAfter=h;
    q.Cash=1970;q.Earned=990;q.Source=Bag("100");
    Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.Rejected,"pending exact actor blocks a new bag redemption");
    Check(VirtualBagStore.MarkPublished(db,receipt)&&!VirtualBagStore.MarkPublished(db,receipt),"exact ack once");
    Check(Settle(op,out _)==BagRedemptionStatus.Rejected&&CharacterRow().Money==1970,"old operation token cannot consume a newly equipped bag");
    // Two callers with the same captured item and wallet cannot both redeem.
    var raceScope=Scope();
    BagRedemptionStatus Attempt()
    {
        try{using var local=new ServerBD("MainDB");return VirtualBagStore.Settle(local,q,Guid.NewGuid(),raceScope,now,out _);}
        catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1213||e.Number==1205){return BagRedemptionStatus.Rejected;}
    }
    var tasks=new[]{Task.Run(Attempt),Task.Run(Attempt)};Task.WaitAll(tasks);
    Check(tasks.Count(t=>t.Result==BagRedemptionStatus.Applied)==1&&CharacterRow().Money==2067&&!db.ItemsData.Any(x=>x.AutoId==q.Source.AutoId),"concurrent redemption exactly once");
    var winner=db.GetTable<BagRedemptionReceipt>().Single(x=>x.ItemSqlId==q.Source.AutoId);
    Check(VirtualBagStore.MarkPublished(db,winner),"winner exact acknowledgement");
    q.Cash=2067;q.Earned=1087;q.Source=Bag("1");
    Check(Settle(Guid.NewGuid(),out var tiny)==BagRedemptionStatus.Applied&&tiny.Payout==0&&tiny.CashBefore==tiny.CashAfter&&VirtualBagStore.MarkPublished(db,tiny),"one unit retains original floor-zero payout");
    db.Execute("INSERT INTO items_data(auto_id,data_id,item_id,item_count,item_data,location,slotId) VALUES(@id,@owner,12,1,'1000','accessories',8)",new DataParameter("id",receipt.ItemSqlId),new DataParameter("owner",owner));
    q.Source=Scope().Single(x=>x.AutoId==receipt.ItemSqlId);
    Check(Settle(Guid.NewGuid(),out _)==BagRedemptionStatus.Rejected&&CharacterRow().Money==2067,"even resurrected consumed SQL identity cannot redeem again");
    db.ItemsData.Where(x=>x.AutoId==receipt.ItemSqlId).Delete();
    for(short i=1;i<100;i++)db.InsertWithInt32Identity(new ItemsData{DataId=owner,Location="inventory",SlotId=i,ItemId=1,ItemCount=1,ItemData=""});
    q.Source=Bag("100");
    Check(Settle(Guid.NewGuid(),out var full)==BagRedemptionStatus.Applied&&full.CashAfter==2164&&Scope().Length==100&&VirtualBagStore.MarkPublished(db,full),"full personal inventory still redeems equipped bag without moving unrelated items");
}
finally
{
    db.GetTable<BagRedemptionReceipt>().Where(x=>x.Actor==actor).Delete();db.ItemsData.Where(x=>x.DataId==owner).Delete();
    db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();
}
Console.WriteLine($"{checks} virtual bag checks passed.");
