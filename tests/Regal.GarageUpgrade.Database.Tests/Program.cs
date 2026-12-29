using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(GarageUpgradeStore.Next(-1)==0&&GarageUpgradeStore.Next(5)==7&&GarageUpgradeStore.Next(6)==-2&&GarageUpgradeStore.Next(9)==-2,"actual next grade and skip parking");
Check(GarageUpgradeStore.Donate(7)&&GarageUpgradeStore.Donate(8)&&GarageUpgradeStore.Donate(9)&&!GarageUpgradeStore.Donate(5),"actual premium grades");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var cfg=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
cfg.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(cfg.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{cfg});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="HU"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',10000,100,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
int house=1300000+actor,garage=house+1,bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=77});
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house.ToString(),Owner=name,Type=2,Position="{}",Price=20000,Garage=garage,Bank=bank,Roommates="{\"Other_User\":{\"isPark\":true}}",Locked=0,Healkit=1,Alarm=0});
int idbase=Math.Max(db.Vehicles.Select(x=>x.AutoId).DefaultIfEmpty(0).Max(),db.Garages.Select(x=>x.CarSlots).ToArray().SelectMany(x=>AdminClearVehicleStore.ParseSlots(x)?.Values.ToArray()??Array.Empty<int>()).DefaultIfEmpty(0).Max())+1000;
var cars=new[]{
new HouseSaleCar{Id=idbase,Owner=name,Number="GU"+idbase,Model="adder",KeyNum=1,Position="{\"x\":1}",Rotation="{}"},
new HouseSaleCar{Id=idbase+1,Owner="Other_User",Number="GU"+(idbase+1),Model="adder",KeyNum=2,Position="",Rotation=""},
new HouseSaleCar{Id=idbase+2,Owner=name,Number="GU"+(idbase+2),Model="adder",KeyNum=3,Position="",Rotation=""},
new HouseSaleCar{Id=idbase+3,Owner=name,Number="GU"+(idbase+3),Model="adder",KeyNum=4,Position="{}",Rotation="{}"}};
foreach(var v in cars)db.Execute("INSERT INTO vehicles(auto_id,number,holder,model,health,fuel,components,position,rotation,keynum,dirt,tag) VALUES (@id,@number,@owner,@model,100,20,'{}',@pos,@rot,@key,0,'')",new DataParameter("id",v.Id),new DataParameter("number",v.Number),new DataParameter("owner",v.Owner),new DataParameter("model",v.Model),new DataParameter("pos",v.Position),new DataParameter("rot",v.Rotation),new DataParameter("key",v.KeyNum));
string slots=$"{{\"0\":{idbase},\"1\":{idbase+1}}}";
db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,slots).Update();
var property=new HouseUpgradeQuote{Actor=actor,Login=login,Owner=name,House=house,Type=2,MarketPrice=20000,Bank=bank,Garage=garage,Epoch=1,Action=3,Healkit=true,Alarm=false};
var q=new GarageUpgradeQuote{Property=property,BaseType=0,Upgrade=-1,Current=0,Next=1,Price=2000,Donate=false,Slots=slots,Rooms="{\"Other_User\":{\"isPark\":true}}"};
var s=new GarageUpgradeSnapshot{Quote=q,Cash=10000,Rb=100,Cars=cars,Order=new[]{new GarageUpgradeCar{Id=idbase,Native=2},new GarageUpgradeCar{Id=idbase+1},new GarageUpgradeCar{Id=idbase+2},new GarageUpgradeCar{Id=idbase+3,Native=1}}};
var plan=GarageUpgradeStore.Plan(s);
Check(plan!=null&&plan.Slots[0]==idbase&&plan.Slots[1]==idbase+1&&plan.Slots[2]==idbase+2&&plan.Move.SequenceEqual(new[]{idbase})&&plan.Spawn.SequenceEqual(new[]{idbase+1,idbase+2})&&!plan.Slots.ContainsValue(idbase+3),"preserve assigned resident, add available owner and leave outdoor untouched");
Guid op=Guid.NewGuid();GarageUpgradeResult Buy()=>GarageUpgradeStore.Buy(db,s,op,_=>false,now);
bool Clean()=>db.Characters.Single(x=>x.Uuid==actor).Money==10000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Garages.Single(x=>x.Id==garage).Upgraded==-1&&db.Vehicles.Single(x=>x.AutoId==idbase).Position==cars[0].Position;
try{
Check(GarageUpgradeStore.Valid(q)&&Clean(),"exact upgrade fixture");
q.Next=2;Check(Buy()==null&&Clean(),"invalid skipped grade");q.Next=1;
q.Donate=true;Check(Buy()==null&&Clean(),"wrong currency");q.Donate=false;
q.Slots="{}";Check(Buy()==null&&Clean(),"stale slots");q.Slots=slots;
s.Cash--;Check(Buy()==null&&Clean(),"stale cash");s.Cash++;
s.Rb--;Check(Buy()==null&&Clean(),"stale RB");s.Rb++;
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON garage_upgrade_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Clean(),"receipt failure rolls back grade and balance");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return GarageUpgradeStore.Buy(conn,s,op,_=>false,now);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact upgrade once");var r=race.Single(x=>x!=null).Receipt;
Check(db.Characters.Single(x=>x.Uuid==actor).Money==8000&&db.Accounts.Single(x=>x.Login==login).Redbucks==100&&db.Garages.Single(x=>x.Id==garage).Upgraded==1&&AdminClearVehicleStore.ParseSlots(db.Garages.Single(x=>x.Id==garage).CarSlots).Count==3&&db.Houses.Single(x=>x.Id==house.ToString()).Healkit==1,"cash grade exact, slots, prior flags unchanged");
Check(GarageUpgradeStore.HasPending(db,actor,house,garage)&&GarageUpgradeStore.HasPending(db,0,-1,-1,login)&&Buy()==null,"pending scope, same-account alternate and replay reject");
Check(AdminClearVehicleStore.PendingGarageSlot(db,idbase)&&!AdminClearVehicleStore.PendingGarageSlot(db,idbase+3),"pending upgrade protects assigned vehicle but not unrelated outdoor");
property.Action=2;Check(HouseUpgradeStore.Buy(db,property,Guid.NewGuid(),8000,now)==null,"pending garage blocks paid home flag");property.Action=3;
Check(string.IsNullOrEmpty(db.Vehicles.Single(x=>x.AutoId==idbase).Position)&&string.IsNullOrEmpty(db.Vehicles.Single(x=>x.AutoId==idbase).Rotation),"exact old interior position normalized, outdoor stays untouched");
db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,"{}").Update();Check(!GarageUpgradeStore.Reconcile(db,r),"divergent slots deny startup ACK");db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,r.SlotsAfter).Update();
Check(GarageUpgradeStore.Reconcile(db,r)&&!GarageUpgradeStore.Reconcile(db,r),"exact recovery");
cars[0].Position=null;cars[0].Rotation=null;
db.Garages.Where(x=>x.Id==garage).Set(x=>x.Upgraded,5).Update();
q.Upgrade=5;q.Current=5;q.Next=7;q.Price=40;q.Donate=true;q.Slots=r.SlotsAfter;s.Cash=8000;s.Rb=100;s.Order[1].Native=2;s.Order[2].Native=2;op=Guid.NewGuid();r=Buy()?.Receipt;
Check(r!=null&&db.Accounts.Single(x=>x.Login==login).Redbucks==60&&db.Characters.Single(x=>x.Uuid==actor).Money==8000&&db.Garages.Single(x=>x.Id==garage).Upgraded==7&&GarageUpgradeStore.Reconcile(db,r),"RB grade skip6 exact and cash unchanged");
Console.WriteLine($"{checks} garage upgrade checks passed.");
}finally{db.GetTable<GarageUpgradeReceipt>().Where(x=>x.Actor==actor).Delete();db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Vehicles.Where(x=>x.AutoId>=idbase&&x.AutoId<=idbase+3).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login).Delete();db.Characters.Where(x=>x.Uuid==actor).Delete();}
