using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;}
var now=DateTime.UtcNow;var position=new GroundPosition(1,2,3,0,0,0,0);
ItemsData Bag(int actor,int id)=>new ItemsData{AutoId=id,DataId="char_"+actor,Location="accessories",SlotId=8,ItemId=-5,ItemCount=1,ItemData="1_2_True"};
ItemsData Row(int bag,int id,int slot,int count,short item=13,string data="abc")=>new ItemsData{AutoId=id,DataId="backpack_"+bag,Location="backpack",SlotId=(short)slot,ItemId=item,ItemCount=count,ItemData=data};
var equipped=Bag(7,12);var sample=Row(12,13,20,50);
Check(GroundDropStore.ValidBackpackBinding(7,equipped,new[]{equipped},21,new[]{sample}),"actual dynamic backpack last slot permitted");
Check(!GroundDropStore.ValidBackpackBinding(7,equipped,new[]{equipped},20,new[]{sample}),"capacity exact boundary rejects");
Check(!GroundDropStore.ValidBackpackBinding(8,equipped,new[]{equipped},21,new[]{sample}),"another character cannot bind equipped bag");
Check(!GroundDropStore.ValidBackpackBinding(7,equipped,Array.Empty<ItemsData>(),21,new[]{sample}),"unequipped bag rejected");
var alias=Row(12,14,0,1);alias.DataId="BACKPACK_12";
Check(!GroundDropStore.ValidBackpackScope(12,21,new[]{alias}),"case alias is not canonical backpack owner");
Check(!GroundDropStore.ValidBackpackScope(12,21,new[]{sample,Row(12,14,20,1)}),"duplicate backpack slot rejects");
Check(GroundDropStore.OwnerVariants("backpack_12").Length==256&&GroundDropStore.OwnerVariants("backpack_12").Contains("BACKPACK_12"),"indexed case-alias variants exact bag suffix");
Check(GroundDropStore.PendingBackpackScopesSafe(7,12,new[]{12,13},new[]{12},new[]{13},new[]{(13,"char_7")}),"exact captured cross-scope prior move allowed for writer readback");
Check(!GroundDropStore.PendingBackpackScopesSafe(7,12,new[]{12},new[]{12},new[]{13},new[]{(13,"unrelated")}),"uncaptured old persisted backpack identity blocks move-away queue");
Check(!GroundDropStore.PendingBackpackScopesSafe(7,12,new[]{12},new[]{12},Array.Empty<int>(),new[]{(15,"BACKPACK_12")}),"uncaptured pending alias into actual backpack blocks");
Check(GroundDropStore.PendingBackpackScopesSafe(7,12,new[]{12},new[]{12},Array.Empty<int>(),new[]{(15,"backpack_99")}),"unrelated backpack pending not blocked");
Check(!GroundDropStore.PendingBackpackScopesSafe(7,12,new[]{12,12},new[]{12},Array.Empty<int>(),Array.Empty<(int,string)>()),"duplicate captured identities reject");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
 throw new InvalidOperationException("Use disposable non3306 regal_exam_test.");
var connection=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
connection.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(connection.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{connection});
using var db=new ServerBD("MainDB");
string tag="BG"+Guid.NewGuid().ToString("N")[..6];
(int Id,string Login,string Name) Actor(string suffix)
{
 string first=tag+suffix,login=first+"user",name=first+"_User";
 db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',1000,'','[]',0,0)",new DataParameter("first",first));
 int id=db.Execute<int>("SELECT LAST_INSERT_ID()");
 db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=first,Ip="127.0.0.1",Socialclub=first,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=id,Character2=-1,Character3=-2,Characters=$"[{id},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
 return (id,login,name);
}
var a=Actor("A");var b=Actor("B");
equipped=Bag(a.Id,0);equipped.AutoId=db.InsertWithInt32Identity(equipped);
var otherBag=Bag(b.Id,0);otherBag.AutoId=db.InsertWithInt32Identity(otherBag);
string owner=GroundDropStore.BackpackOwner(equipped.AutoId);
var source=Row(equipped.AutoId,0,20,50);source.AutoId=db.InsertWithInt32Identity(source);
var unrelated=Row(equipped.AutoId,0,1,3,1,"");unrelated.AutoId=db.InsertWithInt32Identity(unrelated);
ItemsData[] CharScope(int id)=>db.ItemsData.Where(x=>x.DataId=="char_"+id).ToArray();
ItemsData[] BagScope()=>db.ItemsData.Where(x=>x.DataId==owner).ToArray();
GroundDropResult Drop(Guid op,int amount)=>GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,op,equipped,CharScope(a.Id),21,BagScope(),source,amount,4000,position,position,now);
try
{
 var charBefore=CharScope(a.Id);var before=BagScope();
 Check(GroundDropStore.DropBackpack(db,b.Id,b.Login,b.Name,Guid.NewGuid(),equipped,CharScope(b.Id),21,before,source,20,4000,position,position,now)==null,"wrong equipped owner rejects in DB entrypoint");
 Check(GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,charBefore,20,before,source,20,4000,position,position,now)==null,"actual source exceeds declared backpack slot capacity");
 Check(Drop(Guid.NewGuid(),51)==null,"overdrop rejects");
 Check(GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,charBefore,21,before,source,20,10,position,position,now)==null,"source exceeds actual ordinary stack limit");
 var special=Row(equipped.AutoId,0,3,1,12,"1000");special.AutoId=db.InsertWithInt32Identity(special);
 try{Check(GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,charBefore,21,BagScope(),special,1,10,position,position,now)==null&&db.ItemsData.Any(x=>x.AutoId==special.AutoId),"special virtual cash bag excluded from dedicated ordinary source");}
 finally{db.ItemsData.Where(x=>x.AutoId==special.AutoId).Delete();}
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.Location,"inventory").Set(x=>x.SlotId,(short?)0).Update();
 Check(GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,charBefore,21,before,source,20,4000,position,position,now)==null,"DB unequip invalidates exact captured bag");
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.Location,"accessories").Set(x=>x.SlotId,(short?)8).Update();
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.ItemData,"2_2_True").Update();
 Check(Drop(Guid.NewGuid(),20)==null,"changed equipped metadata rejects");
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.ItemData,"1_2_True").Update();
 var aliasRow=Row(equipped.AutoId,0,2,1);aliasRow.DataId=owner.ToUpperInvariant();aliasRow.AutoId=db.InsertWithInt32Identity(aliasRow);
 try{Check(Drop(Guid.NewGuid(),20)==null,"DB noncanonical backpack owner alias invalidates scope");}finally{db.ItemsData.Where(x=>x.AutoId==aliasRow.AutoId).Delete();}
 db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemCount,49).Update();
 Check(GroundDropStore.DropBackpack(db,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,charBefore,21,before,source,20,4000,position,position,now)==null,"stale backpack stack count rejects");
 db.ItemsData.Where(x=>x.AutoId==source.AutoId).Set(x=>x.ItemCount,50).Update();
 var op=Guid.NewGuid();
 db.Execute("CREATE TRIGGER backpack_drop_test_rollback BEFORE INSERT ON ground_drop_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test rollback'");
 bool fault=false;try{Drop(op,20);}catch{fault=true;}finally{db.Execute("DROP TRIGGER backpack_drop_test_rollback");}
 Check(fault&&FactionResourceTransferStore.EqualScope(before,BagScope())&&!db.GetTable<GroundDropRow>().Any(x=>x.Id==op.ToString("N")),"forced rollback conserves source and world state");
 var partial=Drop(op,20);
 Check(partial!=null&&partial.Item.ItemCount==20&&partial.Item.AutoId!=source.AutoId&&BagScope().Single(x=>x.AutoId==source.AutoId).ItemCount==30&&
    FactionResourceTransferStore.EqualScope(charBefore,CharScope(a.Id))&&partial.Receipt.BackpackBagId==equipped.AutoId&&partial.Receipt.BackpackOwner==owner&&
    partial.Receipt.BackpackCapacity==21&&partial.Receipt.BackpackBeforeHash==FactionResourceTransferStore.ScopeHash(before)&&partial.Receipt.BackpackAfterHash==FactionResourceTransferStore.ScopeHash(BagScope()),
    "atomic partial backpack drop preserves equipped bag and unrelated scope");
 Check(GroundDropStore.Reconcile(db,partial.Receipt),"exact dual-scope startup reconciliation");
 db.ItemsData.Where(x=>x.AutoId==unrelated.AutoId).Set(x=>x.ItemCount,2).Update();
 Check(!GroundDropStore.Reconcile(db,partial.Receipt),"unrelated changed nested slot rejects proof");
 db.ItemsData.Where(x=>x.AutoId==unrelated.AutoId).Set(x=>x.ItemCount,3).Update();
 source=BagScope().Single(x=>x.AutoId==source.AutoId);
 // Simulate a privileged transfer after an unknown publication: same physical
 // bag still cannot be used by a different actor until receipt is acknowledged.
 db.ItemsData.Where(x=>x.AutoId==otherBag.AutoId).Set(x=>x.Location,"inventory").Set(x=>x.SlotId,(short?)0).Update();
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.DataId,"char_"+b.Id).Update();
 var movedBag=CharScope(b.Id).Single(x=>x.AutoId==equipped.AutoId);
 Check(!GroundDropStore.Reconcile(db,partial.Receipt)&&GroundDropStore.HasPending(db,b.Id,null,equipped.AutoId)&&
    GroundDropStore.DropBackpack(db,b.Id,b.Login,b.Name,Guid.NewGuid(),movedBag,CharScope(b.Id),21,BagScope(),source,1,4000,position,position,now)==null,
    "pending exact backpack identity blocks a replacement owner and reconciliation");
 db.ItemsData.Where(x=>x.AutoId==equipped.AutoId).Set(x=>x.DataId,"char_"+a.Id).Update();
 db.ItemsData.Where(x=>x.AutoId==otherBag.AutoId).Set(x=>x.Location,"accessories").Set(x=>x.SlotId,(short?)8).Update();
 var h=partial.Receipt.BackpackAfterHash;partial.Receipt.BackpackAfterHash=new string('c',64);
 Check(!GroundDropStore.MarkPublished(db,partial.Receipt),"forged backpack hash cannot ACK");partial.Receipt.BackpackAfterHash=h;
 Check(GroundDropStore.Reconcile(db,partial.Receipt)&&GroundDropStore.MarkPublished(db,partial.Receipt)&&!GroundDropStore.MarkPublished(db,partial.Receipt),"exact backpack ACK once");
 var pickup=GroundDropStore.Pickup(db,b.Id,b.Login,b.Name,Guid.NewGuid(),partial.Ground,partial.Item,CharScope(b.Id),4000,4000,position,now);
 Check(pickup!=null&&pickup.Item==null&&pickup.Receipt.BackpackBagId==0&&CharScope(b.Id).Any(x=>x.Location=="inventory"&&x.ItemCount==20)&&
   BagScope().Single(x=>x.AutoId==source.AutoId).ItemCount==30&&GroundDropStore.MarkPublished(db,pickup.Receipt),"pickup remains character inventory, source backpack unaffected");
 var whole=Drop(Guid.NewGuid(),30);
 Check(whole!=null&&whole.Item.AutoId==source.AutoId&&!BagScope().Any(x=>x.AutoId==source.AutoId)&&GroundDropStore.MarkPublished(db,whole.Receipt),"whole backpack drop retains exact SQL identity");
 Check(Drop(op,1)==null,"old operation cannot repeat after source removed");
 var expiry=GroundDropStore.Expire(db,Guid.NewGuid(),whole.Ground,whole.Item,whole.Ground.Expires);
 Check(expiry!=null&&GroundDropStore.MarkPublished(db,expiry),"ordinary 360-minute expiry remains exact");
 db.GetTable<GroundDropReceipt>().Where(x=>x.Operation==expiry.Operation).Delete();
 source=Row(equipped.AutoId,0,20,50);source.AutoId=db.InsertWithInt32Identity(source);
 var raceChar=CharScope(a.Id);var raceBag=BagScope();
 GroundDropResult Attempt()
 {
    try{using var local=new ServerBD("MainDB");return GroundDropStore.DropBackpack(local,a.Id,a.Login,a.Name,Guid.NewGuid(),equipped,raceChar,21,raceBag,source,30,4000,position,position,now);}
    catch(MySql.Data.MySqlClient.MySqlException e) when(e.Number==1213||e.Number==1205||e.Number==1020){return null;}
 }
 var tasks=new[]{Task.Run(Attempt),Task.Run(Attempt)};Task.WaitAll(tasks);var wins=tasks.Select(t=>t.Result).Where(v=>v!=null).ToArray();
 Check(wins.Length==1&&BagScope().Single(x=>x.AutoId==source.AutoId).ItemCount==20&&wins[0].Item.ItemCount==30&&GroundDropStore.MarkPublished(db,wins[0].Receipt),"concurrent backpack drop conserves one exact move");
}
finally
{
 foreach(var d in db.GetTable<GroundDropRow>().Where(x=>x.Creator==a.Id||x.Creator==b.Id).ToArray())
 {db.ItemsData.Where(x=>x.DataId==GroundDropStore.Owner(d.Id)).Delete();db.GetTable<GroundDropRow>().Where(x=>x.Id==d.Id).Delete();}
 db.GetTable<GroundDropReceipt>().Where(x=>x.Actor==a.Id||x.Actor==b.Id).Delete();
 db.ItemsData.Where(x=>x.DataId==owner).Delete();
 foreach(var actor in new[]{a,b}){db.ItemsData.Where(x=>x.DataId=="char_"+actor.Id).Delete();db.Accounts.Where(x=>x.Login==actor.Login).Delete();db.Characters.Where(x=>x.Uuid==actor.Id).Delete();}
}
Console.WriteLine($"{checks} backpack ground checks passed.");
