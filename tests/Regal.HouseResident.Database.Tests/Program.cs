using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
 !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var cfg=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
cfg.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(cfg.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{cfg});
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="HR"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,'User',10000,100,'','[]',0,0)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
int house=1300000+actor,garage=house+1,bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=77});
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house.ToString(),Owner=name,Type=2,Position="{}",Price=20000,Garage=garage,Bank=bank,Roommates="{\"Other_User\":{\"isPark\":true}}",Locked=0,Healkit=1,Alarm=0});
int idbase=Math.Max(db.Vehicles.Select(x=>x.AutoId).DefaultIfEmpty(0).Max(),db.Garages.Select(x=>x.CarSlots).ToArray().SelectMany(x=>AdminClearVehicleStore.ParseSlots(x)?.Values.ToArray()??Array.Empty<int>()).DefaultIfEmpty(0).Max())+1000;
var cars=new[]{
new HouseSaleCar{Id=idbase,Owner=name,Number="HR"+idbase,Model="adder",KeyNum=1,Position="{\"x\":1}",Rotation="{}"},
new HouseSaleCar{Id=idbase+1,Owner="Other_User",Number="HR"+(idbase+1),Model="adder",KeyNum=2,Position="",Rotation=""},
new HouseSaleCar{Id=idbase+2,Owner=name,Number="HR"+(idbase+2),Model="adder",KeyNum=3,Position="",Rotation=""},
new HouseSaleCar{Id=idbase+3,Owner=name,Number="HR"+(idbase+3),Model="adder",KeyNum=4,Position="{}",Rotation="{}"}};
foreach(var v in cars)db.Execute("INSERT INTO vehicles(auto_id,number,holder,model,health,fuel,components,position,rotation,keynum,dirt,tag) VALUES (@id,@number,@owner,@model,100,20,'{}',@pos,@rot,@key,0,'')",new DataParameter("id",v.Id),new DataParameter("number",v.Number),new DataParameter("owner",v.Owner),new DataParameter("model",v.Model),new DataParameter("pos",v.Position),new DataParameter("rot",v.Rotation),new DataParameter("key",v.KeyNum));
string slots=$"{{\"0\":{idbase},\"1\":{idbase+1}}}";
db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,slots).Update();
var q=new HouseResidentQuote{Actor=actor,Login=login,Owner=name,Target="Other_User",House=house,Garage=garage,Type=2,BaseType=0,Upgrade=-1,Epoch=10,Action="isPark",Rooms="{\"Other_User\":{\"isPark\":true}}",Slots=slots,Cars=cars.Take(2).Select(x=>new AdminClearVehicleSnapshot{Id=x.Id,Owner=x.Owner,Number=x.Number,Model=x.Model,KeyNum=x.KeyNum}).ToArray()};
q.Interior=new[]{new HouseResidentVehicleCondition{Id=idbase+1,Fuel=12,Dirt=4.5f}};
HouseResidentPlan Apply()=>HouseResidentStore.Apply(db,q);
bool Clean()=>OrgVehicleGovSaleStore.JsonEqual(db.Houses.Single(x=>x.Id==house.ToString()).Roommates,q.Rooms)&&OrgVehicleGovSaleStore.JsonEqual(db.Garages.Single(x=>x.Id==garage).CarSlots,q.Slots);
int guest=0;string guestLogin=tag+"guest",guestName=tag+"_Guest";
try{
Check(HouseResidentStore.Plan(q)?.Removed.SequenceEqual(new[]{idbase+1})==true,"exact target only releases its assigned slot");
q.Owner="Other_User";Check(Apply()==null,"roommate cannot act as owner");q.Owner=name;
q.Target="other_user";Check(Apply()==null&&Clean(),"case alias not a resident target");q.Target="Other_User";
q.Action="unknown";Check(Apply()==null&&Clean(),"invalid action denied");q.Action="isPark";
db.Vehicles.Where(x=>x.AutoId==idbase+1).Set(x=>x.Holder,"Changed_User").Update();Check(Apply()==null&&Clean(),"stale target vehicle holder denied");db.Vehicles.Where(x=>x.AutoId==idbase+1).Set(x=>x.Holder,"Other_User").Update();
string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE UPDATE ON garages FOR EACH ROW BEGIN IF NEW.carSlots<>OLD.carSlots THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'; END IF; END");
try{bool failed=false;try{Apply();}catch{failed=true;}Check(failed&&Clean()&&db.Vehicles.Single(x=>x.AutoId==idbase+1).Fuel==20&&db.Vehicles.Single(x=>x.AutoId==idbase+1).Dirt==0,"failure rolls back resident flags, slots and interior fuel/dirt");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
var race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return HouseResidentStore.Apply(d,q);})));
Check(race.Count(x=>x!=null)==1,"concurrent exact park revoke only once");
var r=race.Single(x=>x!=null);Check(r.Removed.SequenceEqual(new[]{idbase+1})&&db.Vehicles.Count(x=>x.AutoId>=idbase&&x.AutoId<=idbase+3)==4&&AdminClearVehicleStore.ParseSlots(db.Garages.Single(x=>x.Id==garage).CarSlots).Values.SequenceEqual(new[]{idbase}),"owned vehicle rows intact and unrelated slot preserved");
Check(db.Vehicles.Single(x=>x.AutoId==idbase+1).Fuel==12&&db.Vehicles.Single(x=>x.AutoId==idbase+1).Dirt==4.5f,"exact retired interior vehicle preserves live fuel and dirt");
Check(Apply()==null,"stale room and slot replay denied");
q.Rooms=r.Rooms;q.Slots=r.Slots;q.Cars=q.Cars.Take(1).ToArray();q.Interior=Array.Empty<HouseResidentVehicleCondition>();q.Action="isFurniture";r=Apply();Check(r!=null&&r.Removed.Length==0,"furniture access does not release any slot");
q.Rooms=r.Rooms;q.Action="dell";r=Apply();Check(r!=null&&StateHousePurchaseStore.ParseRoommates(r.Rooms).Count==0&&r.Removed.Length==0,"exact resident eviction after revoked park");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES (@first,'Guest',1000,'','[]',0)",new DataParameter("first",tag));
guest=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=guestLogin,Email=guestLogin+"@example.invalid",Password="test",Hwid=tag+"guest",Ip="127.0.0.1",Socialclub=tag+"guest",Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=guest,Character2=-1,Character3=-2,Characters=$"[{guest},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
q.Rooms=System.Text.Json.JsonSerializer.Serialize(new Dictionary<string,object>{{guestName,new{isPark=true,isFurniture=false}}});q.Slots=slots;q.Target=guestName;q.Action="dell";q.SelfLeave=true;
db.Houses.Where(x=>x.Id==house.ToString()).Set(x=>x.Roommates,q.Rooms).Update();db.Garages.Where(x=>x.Id==garage).Set(x=>x.CarSlots,slots).Update();
db.Vehicles.Where(x=>x.AutoId==idbase+1).Set(x=>x.Holder,guestName).Update();
q.Cars=new[]{new AdminClearVehicleSnapshot{Id=idbase,Owner=name,Number=cars[0].Number,Model=cars[0].Model,KeyNum=cars[0].KeyNum},new AdminClearVehicleSnapshot{Id=idbase+1,Owner=guestName,Number=cars[1].Number,Model=cars[1].Model,KeyNum=cars[1].KeyNum}};
Check(Apply()==null&&Clean(),"owner cannot execute another resident's self-leave");
q.Actor=guest;q.Login=guestLogin;q.Action="isPark";Check(Apply()==null&&Clean(),"self capability cannot change parking flags");q.Action="dell";
q.Target=name;Check(Apply()==null&&Clean(),"owner identity cannot be self-evicted");q.Target=guestName;
db.Execute($"CREATE TRIGGER `{fault}` BEFORE UPDATE ON garages FOR EACH ROW BEGIN IF NEW.carSlots<>OLD.carSlots THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'; END IF; END");
try{bool failed=false;try{Apply();}catch{failed=true;}Check(failed&&Clean(),"self leave rollback preserves membership and owner slots");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
race=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var d=new ServerBD("MainDB");return HouseResidentStore.Apply(d,q);})));
Check(race.Count(x=>x!=null)==1,"exact resident self-leave once");
r=race.Single(x=>x!=null);
Check(r.Removed.SequenceEqual(new[]{idbase+1})&&AdminClearVehicleStore.ParseSlots(db.Garages.Single(x=>x.Id==garage).CarSlots).Values.SequenceEqual(new[]{idbase})&&StateHousePurchaseStore.ParseRoommates(db.Houses.Single(x=>x.Id==house.ToString()).Roommates).Count==0,"self leave removes only own membership and slot, owner remains");
Check(Apply()==null,"stale self-leave replay denied");
Console.WriteLine($"{checks} house resident database checks passed.");
}finally{db.Houses.Where(x=>x.Id==house.ToString()).Delete();db.Garages.Where(x=>x.Id==garage).Delete();db.Vehicles.Where(x=>x.AutoId>=idbase&&x.AutoId<=idbase+3).Delete();db.Money.Where(x=>x.Id==bank).Delete();db.Accounts.Where(x=>x.Login==login||x.Login==guestLogin).Delete();db.Characters.Where(x=>x.Uuid==actor||guest>0&&x.Uuid==guest).Delete();}
