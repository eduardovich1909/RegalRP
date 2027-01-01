using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
Check(StateHousePurchaseStore.TryReserve(20000,0.026,out int amount)&&amount==10,"original tax reserve formula");
Check(StateHousePurchaseStore.TryPrice(100,100,0,out int cash)&&cash==0,"exact cash debit");
Check(StateHousePurchaseStore.TryPrice(0,100,6,out cash)&&cash==100&&!StateHousePurchaseStore.TryPrice(0,100,5,out _)&&!StateHousePurchaseStore.TryPrice(-1,100,10,out _),"only existing senior admin may buy zero price, never negative");
Check(!StateHousePurchaseStore.TryReserve(int.MaxValue,double.MaxValue,out _),"invalid reserve overflow denied");
var carA=new HouseSaleCar{Id=10,Owner="Tester",Number="TEST10",Model="adder",KeyNum=1};
var carB=new HouseSaleCar{Id=20,Owner="Tester",Number="TEST20",Model="neon",KeyNum=2,Position="{}",Rotation="{}"};
var carC=new HouseSaleCar{Id=30,Owner="Tester",Number="TEST30",Model="adder",KeyNum=3};
var cars=new[]{carA,carB,carC};
var sequence=new[]{new StateHouseCarPlan{Id=10},new StateHouseCarPlan{Id=20,NormalizePosition=true},new StateHouseCarPlan{Id=30}};
var garagePlan=StateHousePurchaseStore.PlanGarage(new AdminClearGarageSnapshot{Id=1,BaseType=0,Upgrade=-1,Slots="{\"1\":99}"},cars,sequence,_=>false);
Check(garagePlan!=null&&garagePlan.Slots.Values.SequenceEqual(new[]{10,20})&&garagePlan.Spawn.SequenceEqual(new[]{10,20})&&garagePlan.Normalize.SequenceEqual(new[]{20}),"state purchase does not impose total car capacity; only available slots are assigned");
sequence[1].NormalizePosition=false;sequence[0].AlreadyPersonal=true;var parking=StateHousePurchaseStore.PlanGarage(new AdminClearGarageSnapshot{Id=1,BaseType=6,Upgrade=-1,Slots="{}"},cars,sequence,_=>false);
Check(parking!=null&&parking.Spawn.Length==0&&parking.Slots.Count==0,"outside parking only considers legacy first road car even when already spawned");
sequence[0].AlreadyPersonal=false;parking=StateHousePurchaseStore.PlanGarage(new AdminClearGarageSnapshot{Id=1,BaseType=6,Upgrade=-1,Slots="{}"},cars,sequence,_=>false);
Check(parking!=null&&parking.Spawn.SequenceEqual(new[]{10})&&parking.Slots.Count==0,"outside parking no-slot first road car");
Check(StateHousePurchaseStore.RemoveResident("{\"Tester\":{\"isPark\":true},\"Other\":{\"isPark\":false}}","Tester")=="{\"Other\":{\"isPark\":false}}","prior co-residence only removes exact member, preserves unrelated residents");
if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)throw new InvalidOperationException("Disposable localhost DB only");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
using var db=new ServerBD("MainDB");Check(FinanceLedgerStore.ConfigureCapture(db),"finance migration ready");
int Events(int id)=>db.Execute<int>("SELECT COUNT(*) FROM regal_finance_events WHERE actor=@a",new DataParameter("a",id));
int Delta(int id)=>db.Execute<int>("SELECT COALESCE(SUM(delta),0) FROM regal_finance_events WHERE actor=@a AND source='state-house'",new DataParameter("a",id));
var now=DateTime.Now;string tag="SH"+Guid.NewGuid().ToString("N")[..8],login=tag+"user",name=tag+"_User",priorOwner=tag+"_Prior",foreignOwner=tag+"_Other";
db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl,hotel,hotelleft) VALUES (@first,'User',25000,100,'','[]',0,0,3,44)",new DataParameter("first",tag));
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
int house=1_200_000+actor,prior=house+1,garage=house+2,priorGarage=house+3,otherGarage=house+4;
int bank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag,Balance=77});
int vbase=Math.Max(db.Vehicles.Select(v=>v.AutoId).DefaultIfEmpty(0).Max(),db.Garages.Select(g=>g.CarSlots).ToArray().SelectMany(raw=>AdminClearVehicleStore.ParseSlots(raw)?.Values.ToArray()??Array.Empty<int>()).DefaultIfEmpty(0).Max())+1000;
int[] vids=Enumerable.Range(vbase,6).ToArray();string Plate(int i)=>"SH"+(vbase+i).ToString("D6");
for(int i=0;i<5;i++)
    db.Execute("INSERT INTO vehicles(auto_id,number,holder,model,health,fuel,components,position,rotation,keynum,dirt,tag) VALUES (@id,@plate,@owner,'adder',100,20,'{}',@pos,@rot,0,0,'')",new DataParameter("id",vids[i]),new DataParameter("plate",Plate(i)),new DataParameter("owner",i<3?name:foreignOwner),new DataParameter("pos",i==1?"{\"x\":1}":null),new DataParameter("rot",i==1?"{}":null));
string targetSlots=$"{{\"0\":{vids[5]},\"1\":{vids[4]}}}",priorSlots=$"{{\"0\":{vids[0]},\"1\":{vids[3]}}}",priorRooms=$"{{\"{name}\":{{\"isPark\":true}},\"{foreignOwner}\":{{\"isPark\":false}}}}";
db.Insert(new Garages{Id=garage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=targetSlots});
db.Insert(new Garages{Id=priorGarage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots=priorSlots});
db.Insert(new Garages{Id=otherGarage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house.ToString(),Owner="",Type=2,Position="{}",Price=20000,Garage=garage,Bank=bank,Roommates="{}",Locked=0,Healkit=0,Alarm=0});
db.Insert(new Houses{Id=prior.ToString(),Owner=priorOwner,Type=2,Position="{}",Price=100,Garage=priorGarage,Roommates=priorRooms});
var quote=new StateHouseQuote{Actor=actor,Login=login,Name=name,HouseId=house,Type=2,Price=20000,BankId=bank,GarageId=garage,AdminLevel=0,Epoch=1,Rate=0.026,Reserve=10};
var scope=new StateHousePurchaseSnapshot{Quote=quote,Cash=25000,ReserveBefore=77,DbHotel=3,DbHotelLeft=44,Locked=0,Healkit=0,Alarm=0,HousePosition="{}",Roommates="{}",BankHolder=tag,
    TargetGarage=StateHousePurchaseStore.ReadGarage(db,garage),PriorGarage=StateHousePurchaseStore.ReadGarage(db,priorGarage),BuyerCars=StateHousePurchaseStore.ReadBuyerCars(db,name),CarOrder=new[]{new StateHouseCarPlan{Id=vids[0]},new StateHouseCarPlan{Id=vids[1],NormalizePosition=true},new StateHouseCarPlan{Id=vids[2]}}};
scope.OldTargetCars=StateHousePurchaseStore.ReadTargetCars(db,targetSlots,out var missing);scope.MissingTargetCars=missing;Check(StateHousePurchaseStore.TryReadResidence(db,name,out var residence)&&residence?.HouseId==prior,"actual prior co-resident fixture");scope.PriorResidence=residence;
Guid op=Guid.NewGuid();string token=op.ToString("N"),fault=tag+"_failure";int lot=0;
int Cash()=>db.Characters.Single(c=>c.Uuid==actor).Money??-1;
int Reserve()=>db.Money.Single(m=>m.Id==bank).Balance;
string Owner()=>db.Houses.Single(h=>h.Id==house.ToString()).Owner;
string Rooms()=>db.Houses.Single(h=>h.Id==prior.ToString()).Roommates;
string Slots(int id)=>db.Garages.Single(g=>g.Id==id).CarSlots;
bool Unchanged()=>Events(actor)==0&&Owner()==""&&Cash()==25000&&Reserve()==77&&Rooms()==priorRooms&&Slots(garage)==targetSlots&&Slots(priorGarage)==priorSlots&&!db.GetTable<StateHousePurchaseReceipt>().Any(r=>r.Operation==token);
StateHousePurchaseResult Buy(Guid? key=null)=>StateHousePurchaseStore.Buy(db,scope,key??op,_=>false,now,FinanceLedgerStore.AppendStateHouse);
try
{
    Check(StateHousePurchaseStore.Valid(quote)&&Unchanged()&&scope.MissingTargetCars.SequenceEqual(new[]{vids[5]}),"exact state asset, bank, cash, prior garage and dangling old slot fixture");
    var intents=new StateHouseIntentStore();var p=new object();var a=new object();var c=new object();var s=new object();var h=new object();var x=new object();var g=new object();
    var offer=intents.Issue(quote,p,a,c,s,h,x,g,now);Check(offer!=null&&offer.Matches(quote,p,a,c,s,h,x,g,now)&&!offer.Matches(quote,p,a,c,s,h,new object(),g,now),"exact registered shape bound");
    quote.Price++;Check(!offer.Matches(quote,p,a,c,s,h,x,g,now),"price change invalidates offer");quote.Price--;
    Check(intents.Take(actor,offer.Token,p,a,c,new object(),now)==null&&intents.Take(actor,offer.Token,p,a,c,s,now)==offer&&intents.Take(actor,offer.Token,p,a,c,s,now)==null,"session/one-use token");
    offer=intents.Issue(quote,p,a,c,s,h,x,g,now);Check(intents.Take(actor,offer.Token,p,a,c,s,now.AddMinutes(2))==null,"expired state quote");
    quote.Login+="x";Check(Buy()==null&&Unchanged(),"foreign account denied");quote.Login=login;
    scope.Cash--;Check(Buy()==null&&Unchanged(),"stale wallet");scope.Cash++;
    scope.ReserveBefore--;Check(Buy()==null&&Unchanged(),"stale bank reserve");scope.ReserveBefore++;
    scope.Roommates="{\"foreign\":{}}";Check(Buy()==null&&Unchanged(),"unowned target stale roommates not accepted");scope.Roommates="{}";
    db.Houses.Where(h=>h.Id==prior.ToString()).Set(h=>h.Roommates,"{}").Update();Check(Buy()==null&&Owner()==""&&Cash()==25000,"prior co-residence changed");db.Houses.Where(h=>h.Id==prior.ToString()).Set(h=>h.Roommates,priorRooms).Update();
    db.Garages.Where(g=>g.Id==otherGarage).Set(g=>g.CarSlots,$"{{\"0\":{vids[2]}}}").Update();Check(Buy()==null&&Unchanged(),"ambiguous unrelated garage reference denied, no broad deletion");db.Garages.Where(g=>g.Id==otherGarage).Set(g=>g.CarSlots,"{}").Update();
    lot=db.InsertWithInt32Identity(new Auctions{Type=0,ElementId=house+100,CreateUUID=actor+1,LastBetUUID=actor+2,BetCount=2,Title="test",Text="",Image="",EscrowHolder="",CreatePrice=1,LastPrice=2,Time=now.AddHours(1),BetsData=$"[{{\"UUID\":{actor},\"Name\":\"{name}\",\"Bet\":1}}]"});
    Check(Buy()==null&&Unchanged(),"earlier active house auction bidder rejected, not only last bidder");db.Auctions.Where(x=>x.AutoId==lot).Delete();lot=0;
    scope.CarOrder[0].Ticketed=true;Check(Buy()==null&&Unchanged(),"stale impound status rejected");scope.CarOrder[0].Ticketed=false;
    var fuelPending=new StationFuelReceipt{Operation=Guid.NewGuid().ToString("N"),Buyer=actor+999,BizId=0,Target=1,VehicleId=vids[4],OrgId=0,Plate=Plate(4),Model="adder",Price=1,Liters=1,FuelBefore=10,FuelAfter=11,PersistedFuelBefore=10,BuyerBefore=2,BuyerAfter=1,Created=now};
    db.Insert(fuelPending);try{Check(Buy()==null&&Unchanged(),"exact old garage asset pending native fuel cannot be retired");}finally{db.GetTable<StationFuelReceipt>().Where(r=>r.Operation==fuelPending.Operation).Delete();}
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON state_house_purchase_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='test failure'");
    try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Unchanged()&&db.Characters.Single(c=>c.Uuid==actor).Hotel==3&&db.Vehicles.Single(v=>v.AutoId==vids[1]).Position!=null,"receipt failure rolls back owner, bank, wallet, hotel, rooms, slots and normalized car");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON regal_finance_events FOR EACH ROW BEGIN IF NEW.actor={actor} THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='finance failure'; END IF; END");
    try{bool failed=false;try{Buy();}catch(Exception){failed=true;}Check(failed&&Unchanged()&&db.Characters.Single(c=>c.Uuid==actor).Hotel==3&&db.Vehicles.Single(v=>v.AutoId==vids[1]).Position!=null,"finance failure rolls back cash, reserve, ownership, prior residence, garage, hotel and normalized vehicle");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    var result=Buy();Check(result?.Receipt!=null&&Owner()==name&&Cash()==5000&&Reserve()==10&&db.Characters.Single(c=>c.Uuid==actor).Hotel==-1&&db.Characters.Single(c=>c.Uuid==actor).Hotelleft==0,"state-funded exact reserve and cash/owner/hotel committed together");
    Check(Events(actor)==1&&Delta(actor)==-20000,"exact personal house purchase expense, reserve not personal income");
    Check(result.TargetPlan.Spawn.SequenceEqual(new[]{vids[0],vids[1]})&&AdminClearVehicleStore.ParseSlots(Slots(garage)).Values.OrderBy(x=>x).SequenceEqual(new[]{vids[0],vids[1]})&&
      AdminClearVehicleStore.ParseSlots(Slots(priorGarage)).Values.SequenceEqual(new[]{vids[3]})&&Rooms()==StateHousePurchaseStore.RemoveResident(priorRooms,name)&&db.Vehicles.Single(v=>v.AutoId==vids[1]).Position==null&&db.Vehicles.Any(v=>v.AutoId==vids[2]&&v.Holder==name),"exact old associations released, unrelated resident and road car retained, excess vehicle not deleted");
    Check(StateHousePurchaseStore.HasPending(db,actor,house)&&StateHousePurchaseStore.HasPending(db,actor+99,prior)&&Buy(Guid.NewGuid())==null,"pending bound actor and both house scopes block replay");
    result.Receipt.Price++;Check(!StateHousePurchaseStore.MarkPublished(db,result.Receipt),"mismatched ACK rejected");result.Receipt.Price--;
    Check(StateHousePurchaseStore.LoadedProofMatches(result.Receipt,g=>db.Garages.Single(z=>z.Id==g.Id).CarSlots==g.Slots,v=>db.Vehicles.Single(z=>z.AutoId==v.Id).Position==null)&&
        !StateHousePurchaseStore.LoadedProofMatches(result.Receipt,g=>g.Id!=garage,_=>true),"startup exact loaded garage and normalized vehicle proof required");
    db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,11).Update();Check(!StateHousePurchaseStore.Reconcile(db,result.Receipt),"startup exact reserve proof required");db.Money.Where(m=>m.Id==bank).Set(m=>m.Balance,10).Update();
    Check(StateHousePurchaseStore.Reconcile(db,result.Receipt)&&!StateHousePurchaseStore.Reconcile(db,result.Receipt)&&!StateHousePurchaseStore.HasPending(db,actor,house)&&Cash()==5000&&Owner()==name,"startup exact proof ACKs once without duplicate grant");
    Check(Buy()==null&&Events(actor)==1&&Delta(actor)==-20000,"replay and startup ACK do not duplicate expense");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");if(lot>0)db.Auctions.Where(x=>x.AutoId==lot).Delete();db.GetTable<StateHousePurchaseReceipt>().Where(r=>r.Buyer==actor).Delete();db.Execute("DELETE FROM regal_finance_events WHERE actor=@a",new DataParameter("a",actor));db.Houses.Where(x=>x.Id==house.ToString()||x.Id==prior.ToString()).Delete();db.Garages.Where(x=>x.Id==garage||x.Id==priorGarage||x.Id==otherGarage).Delete();db.Vehicles.Where(v=>vids.Contains(v.AutoId)).Delete();db.Money.Where(m=>m.Id==bank).Delete();db.Accounts.Where(a=>a.Login==login).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
// Competing independent buyers and actual admin-only free parking, in an isolated second fixture.
string tag2="S2"+Guid.NewGuid().ToString("N")[..8];int[] actors=new int[2];string[] logins=new string[2],names=new string[2];
for(int i=0;i<2;i++)
{
    string first=tag2+i;logins[i]=first+"user";names[i]=first+"_User";
    db.Execute("INSERT INTO characters(firstname,lastname,money,earnedmoney,SelectedQuest,biz,demorgan,adminlvl,hotel,hotelleft) VALUES (@first,'User',1000,0,'','[]',0,0,-1,0)",new DataParameter("first",first));
    actors[i]=db.Execute<int>("SELECT LAST_INSERT_ID()");db.Insert(new Accounts{Login=logins[i],Email=logins[i]+"@example.invalid",Password="test",Hwid=first,Ip="127.0.0.1",Socialclub=first,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=actors[i],Character2=-1,Character3=-2,Characters=$"[{actors[i]},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""});
}
int target=1_800_000+actors[0],targetGarage=target+1,freeHouse=target+2,freeGarage=target+3;
int raceBank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag2,Balance=0}),freeBank=db.InsertWithInt32Identity(new Moneys{Type=2,Holder=tag2,Balance=77});
db.Insert(new Garages{Id=targetGarage,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});db.Insert(new Garages{Id=freeGarage,Type=6,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=target.ToString(),Owner="",Type=2,Position="{}",Price=300,Garage=targetGarage,Bank=raceBank,Roommates="{}",Locked=0});db.Insert(new Houses{Id=freeHouse.ToString(),Owner="",Type=7,Position="{}",Price=0,Garage=freeGarage,Bank=freeBank,Roommates="{}",Locked=0});
StateHousePurchaseSnapshot RaceScope(int i,bool free=false)=>new StateHousePurchaseSnapshot{Quote=new StateHouseQuote{Actor=actors[i],Login=logins[i],Name=names[i],HouseId=free?freeHouse:target,Type=free?7:2,Price=free?0:300,BankId=free?freeBank:raceBank,GarageId=free?freeGarage:targetGarage,AdminLevel=free?6:0,Rate=0.026,Reserve=0},Cash=1000,ReserveBefore=free?77:0,DbHotel=-1,DbHotelLeft=0,Locked=0,Alarm=0,Healkit=null,HousePosition="{}",Roommates="{}",BankHolder=tag2,TargetGarage=StateHousePurchaseStore.ReadGarage(db,free?freeGarage:targetGarage),BuyerCars=Array.Empty<HouseSaleCar>(),OldTargetCars=Array.Empty<HouseSaleCar>(),MissingTargetCars=Array.Empty<int>(),CarOrder=Array.Empty<StateHouseCarPlan>()};
try
{
    // Nullable legacy healkit is explicitly captured rather than assumed.
    var scopes=new[]{RaceScope(0),RaceScope(1)};foreach(var z in scopes)z.Healkit=db.Houses.Single(h=>h.Id==target.ToString()).Healkit;
    using var start=new ManualResetEventSlim();var tasks=scopes.Select(sc=>Task.Run(()=>{using var conn=new ServerBD("MainDB");start.Wait();return StateHousePurchaseStore.Buy(conn,sc,Guid.NewGuid(),_=>false,now,FinanceLedgerStore.AppendStateHouse);})).ToArray();start.Set();var results=await Task.WhenAll(tasks);
    Check(results.Count(r=>r!=null)==1,"two competing independent buyers yield one durable property purchase");
    int winner=results[0]!=null?0:1,loser=1-winner;
    Check(db.Houses.Single(h=>h.Id==target.ToString()).Owner==names[winner]&&db.Characters.Single(c=>c.Uuid==actors[winner]).Money==700&&db.Characters.Single(c=>c.Uuid==actors[loser]).Money==1000&&
        StateHousePurchaseStore.MarkPublished(db,results[winner].Receipt),"winner only debited once; losing buyer untouched; exact ACK");
    Check(Events(actors[winner])==1&&Delta(actors[winner])==-300&&Events(actors[loser])==0,"only winning buyer records one expense");
    var free=RaceScope(loser,true);free.Healkit=db.Houses.Single(h=>h.Id==freeHouse.ToString()).Healkit;
    Check(StateHousePurchaseStore.Buy(db,free,Guid.NewGuid(),_=>false,now,FinanceLedgerStore.AppendStateHouse)==null,"zero quote cannot promote ordinary persisted admin role");
    db.Characters.Where(c=>c.Uuid==actors[loser]).Set(c=>c.Adminlvl,6).Update();
    var bought=StateHousePurchaseStore.Buy(db,free,Guid.NewGuid(),_=>false,now,FinanceLedgerStore.AppendStateHouse);
    Check(bought?.Receipt!=null&&bought.Receipt.LockedAfter==0&&db.Houses.Single(h=>h.Id==freeHouse.ToString()).Owner==names[loser]&&db.Characters.Single(c=>c.Uuid==actors[loser]).Money==1000&&db.Money.Single(b=>b.Id==freeBank).Balance==0&&StateHousePurchaseStore.MarkPublished(db,bought.Receipt),"actual senior admin free type7 purchase retains parking lock and no cash mint");
    Check(Events(actors[loser])==0&&Delta(actors[loser])==0,"zero-price senior admin purchase creates no dollar event");
}
finally
{
    db.GetTable<StateHousePurchaseReceipt>().Where(r=>actors.Contains(r.Buyer)).Delete();foreach(int a in actors)db.Execute("DELETE FROM regal_finance_events WHERE actor=@a",new DataParameter("a",a));db.Houses.Where(h=>h.Id==target.ToString()||h.Id==freeHouse.ToString()).Delete();db.Garages.Where(g=>g.Id==targetGarage||g.Id==freeGarage).Delete();db.Money.Where(b=>b.Id==raceBank||b.Id==freeBank).Delete();db.Accounts.Where(a=>logins.Contains(a.Login)).Delete();db.Characters.Where(c=>actors.Contains(c.Uuid)).Delete();
}
Console.WriteLine($"{checks} state house acquisition checks passed.");
