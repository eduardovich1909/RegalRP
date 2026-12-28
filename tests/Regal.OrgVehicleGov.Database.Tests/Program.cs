using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;
using NeptuneEvo.Table.Models;
using System.Text.Json;

if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_exam_test"||
    Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1"||
    !uint.TryParse(Environment.GetEnvironmentVariable("REGAL_DB_PORT"),out var port)||port==3306||port<1024||port>65535)
    throw new InvalidOperationException("Use separate disposable regal_exam_test on localhost, non-3306 port.");
var config=new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),
    Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_exam_test");
config.ConnectionString=new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(config.ConnectionString){Port=port}.ConnectionString;
DataConnection.DefaultSettings=new DatabaseSettings(new[]{config});
var tag="orggov_"+Guid.NewGuid().ToString("N")[..12];
int checks=0;
void Check(bool v,string label){if(!v)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);checks++;}
int sell=(int)RankToAccess.OrgSellCar;
string allow=JsonSerializer.Serialize(new[]{sell}),deny=allow,empty="[]";
string ranks="{\"0\":{\"Name\":\"Member\",\"Salary\":0,\"MaxScore\":0,\"Access\":"+allow+"},\"1\":{\"Name\":\"None\",\"Salary\":0,\"MaxScore\":0,\"Access\":[]}}";
string departments="{\"1\":{\"Name\":\"A\",\"Tag\":\"A\",\"Date\":\"2025-01-01T00:00:00\",\"Ranks\":{\"1\":{\"Name\":\"R\",\"Access\":"+allow+",\"Lock\":"+deny+"},\"2\":{\"Name\":\"D\",\"Access\":[],\"Lock\":"+deny+"}}}}";
var role=new OrgVehicleGovSaleSnapshot{Uuid=10,OwnerUuid=10,MemberRank=1,DepartmentId=1,DepartmentRank=2,
    Access=empty,Lock=deny,Ranks=ranks,Departments=departments};
Check(OrgVehicleGovSaleStore.CanSell(role),"owner default precedes personal denial");
role.OwnerUuid=11;role.Access=allow;Check(OrgVehicleGovSaleStore.CanSell(role),"personal allow precedes personal deny");
role.Access=empty;Check(!OrgVehicleGovSaleStore.CanSell(role),"personal deny precedes department");
role.Lock=empty;role.DepartmentRank=1;Check(OrgVehicleGovSaleStore.CanSell(role),"department allow precedes department deny");
role.DepartmentRank=2;role.MemberRank=0;Check(!OrgVehicleGovSaleStore.CanSell(role),"department deny precedes rank allow");
role.DepartmentId=0;Check(OrgVehicleGovSaleStore.CanSell(role),"rank allow fallback");
role.MemberRank=1;Check(!OrgVehicleGovSaleStore.CanSell(role),"no rank permission denies");
role.MemberRank=0;role.Access="null";Check(!OrgVehicleGovSaleStore.CanSell(role),"malformed access fails closed");role.Access=empty;
role.Ranks="{\"0\":{\"Access\":"+allow+"},\"0\":{\"Access\":[]}}";Check(!OrgVehicleGovSaleStore.CanSell(role),"duplicate rank key fails closed");
role.Ranks=ranks;role.Departments="{}";
role.Ranks="-1";role.MemberRank=0;Check(!OrgVehicleGovSaleStore.CanSell(role),"legacy default member cannot sell");
role.MemberRank=1;Check(OrgVehicleGovSaleStore.CanSell(role),"legacy default deputy may sell");
Check(OrgVehicleGovSaleStore.RankSnapshotMatches("-1",OrgVehicleGovSaleStore.DefaultRanksJson())&&
    !OrgVehicleGovSaleStore.RankSnapshotMatches("-1",ranks),"legacy default exact snapshot only");
role.Ranks=ranks;role.MemberRank=0;
Check(OrgVehicleGovSaleStore.JsonEqual("{\"a\":1,\"b\":[2]}","{\"b\":[2],\"a\":1}"),"JSON object order not authority");
Check(!OrgVehicleGovSaleStore.JsonEqual("{\"a\":1,\"a\":1}","{\"a\":1}"),"duplicate JSON is ambiguous");
using var db=new ServerBD("MainDB");
db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan) VALUES ('Org','Seller',100,'','[]',0)");
int actor=db.Execute<int>("SELECT LAST_INSERT_ID()");
var now=DateTime.Now;
var account=new Accounts{Login=tag,Email=tag+"@example.invalid",Password="test",Hwid=tag,Ip="127.0.0.1",Socialclub=tag,Vipdate=now,
    Promocodes="[]",Bonuscodes="[]",Viplvl=3,Character1=actor,Character2=-1,Character3=-2,Characters=$"[{actor},-2,-2,-2,-2,-2]",
    @case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga=""};
db.Insert(account);
int org=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+1,Name="TestOrg",Ranks=ranks,Departments=departments,Status=1});
int otherOrg=db.InsertWithInt32Identity(new Organizations{OwnerUUID=actor+2,Name="OtherOrg",Ranks=ranks,Departments=departments,Status=1});
const string number="OGV001A",other="OGV002A";
Check(!db.Orgranks.Any(m=>m.Uuid==actor||m.Id==org||m.Id==otherOrg)&&
    !db.Orgvehicles.Any(v=>v.Organization==org||v.Organization==otherOrg||v.Number==number||v.Number==other)&&
    PurchaseStore.CountPlateVehicles(db,number)==0&&PurchaseStore.CountPlateItems(db,number)==0&&OrgVehicleGovSaleStore.EmptyTrunk(db,number),
    "isolated organization fixture has no dangling membership, vehicle or plate references");
var membership=new Orgranks{Uuid=actor,Name="Org_Seller",Id=org,Rank=0,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now};
db.Insert(membership);
var vehicle=new Orgvehicles{Organization=org,Number=number,Model="adder",Position=0,Rank=2,Components="{}",Dirt=0,Petrol=100};
db.Insert(vehicle);
db.Insert(new Orgvehicles{Organization=otherOrg,Number=other,Model="neon",Position=0,Rank=0,Components="{}",Dirt=0,Petrol=100});
var s=new OrgVehicleGovSaleSnapshot{Uuid=actor,Login=tag,ActorName="Org_Seller",OrgId=org,OwnerUuid=actor+1,OrgStatus=true,
    MemberRank=0,DepartmentId=0,DepartmentRank=0,Access=empty,Lock=empty,Ranks=ranks,Departments=departments,Joined=now,
    Number=number,Model="adder",Slot=0,VehicleRank=2,MarketPrice=1000,Vip=3,Amount=500};
var operation=Guid.NewGuid();string source=OrgVehicleGovSaleStore.Source(org,number,operation),trigger=tag+"_payout",trade=Guid.NewGuid().ToString("N");
OrgVehicleGovSaleResult Sell()=>OrgVehicleGovSaleStore.Release(db,s,operation);
bool Unchanged()=>db.Orgvehicles.Count(v=>v.Organization==org&&v.Number==number)==1&&db.Characters.Single(c=>c.Uuid==actor).Money==100&&!db.GetTable<PayoutRow>().Any(r=>r.Source==source);
try
{
    var intents=new OrgVehicleGovSaleIntentStore();var a=new object();var c=new object();var session=new object();var member=new object();var organization=new object();var asset=new object();
    var intent=intents.Issue(s,a,c,session,member,organization,asset,now);
    Check(intent!=null&&intents.Take(actor,intent.Token,a,c,new object(),now)==null&&intents.Take(actor,Guid.NewGuid(),a,c,session,now)==null,"token actor bound");
    Check(intent.Matches(s,a,c,session,member,organization,asset,now)&&!intent.Matches(s,a,c,session,new object(),organization,asset,now),"token membership object bound");
    s.OwnerUuid=actor;Check(!intent.Matches(s,a,c,session,member,organization,asset,now),"token owner changes stale");s.OwnerUuid=actor+1;
    Check(intents.Take(actor,intent.Token,a,c,session,now)==intent&&intents.Take(actor,intent.Token,a,c,session,now)==null,"token single use");
    intent=intents.Issue(s,a,c,session,member,organization,asset,now);
    Check(intents.Take(actor,intent.Token,a,c,session,now.AddMinutes(2))==null,"token expiry");
    s.Vip=4;s.Amount=600;Check(Sell()==null&&Unchanged(),"stale VIP");s.Vip=3;s.Amount=500;
    s.MarketPrice=2000;Check(Sell()==null&&Unchanged(),"wrong quote amount");s.MarketPrice=1000;
    s.Login="not_owner";Check(Sell()==null&&Unchanged(),"wrong account");s.Login=tag;
    db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.@lock,deny).Update();
    Check(Sell()==null&&Unchanged(),"persisted personal denial blocks stale allow");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.@lock,empty).Update();
    db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Rank,1).Update();Check(Sell()==null&&Unchanged(),"persisted rank stale");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Rank,0).Update();
    using(var revokeDb=new ServerBD("MainDB"))
    {
        using var tx=revokeDb.BeginTransaction();
        revokeDb.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.@lock,deny).Update();
        var pending=Task.Run(()=>{using var waiting=new ServerBD("MainDB");return OrgVehicleGovSaleStore.Release(waiting,s,operation);});
        await Task.Delay(50);
        tx.Commit();
        Check(await pending==null&&Unchanged(),"concurrent persisted permission revocation wins over stale sale");
        db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.@lock,empty).Update();
    }
    db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Demorgan,1).Update();
    Check(Sell()==null&&Unchanged(),"persisted demorgan denies");
    db.Characters.Where(c=>c.Uuid==actor).Set(c=>c.Demorgan,0).Update();
    db.Insert(new InventoryTradeRow{Id=trade,First=actor,Second=actor+1,State=0});
    Check(Sell()==null&&Unchanged(),"pending character trade denies");
    db.GetTable<InventoryTradeRow>().Where(t=>t.Id==trade).Delete();

    db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.DepartmentId,1).Update();Check(Sell()==null&&Unchanged(),"persisted department stale");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.DepartmentId,0).Update();
    db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Id,otherOrg).Update();Check(Sell()==null&&Unchanged(),"membership changed org");db.Orgranks.Where(m=>m.Uuid==actor).Set(m=>m.Id,org).Update();
    db.Insert(new Orgranks{Uuid=actor,Name="Org_Seller",Id=otherOrg,Rank=0,DepartmentId=0,DepartmentRank=0,Access=empty,@lock=empty,Date=now});
    Check(Sell()==null&&Unchanged(),"duplicate global membership refuses");db.Orgranks.Where(m=>m.Uuid==actor&&m.Id==otherOrg).Delete();
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.OwnerUUID,actor).Update();Check(Sell()==null&&Unchanged(),"persisted owner changed");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.OwnerUUID,actor+1).Update();
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Ranks,"{}").Update();Check(Sell()==null&&Unchanged(),"persisted ranks mismatch");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Ranks,ranks).Update();
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Departments,"{}").Update();Check(Sell()==null&&Unchanged(),"persisted department ranks mismatch");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Departments,departments).Update();
    db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Status,(sbyte?)0).Update();Check(Sell()==null&&Unchanged(),"persisted organization status stale");db.Organizations.Where(o=>o.Organization==org).Set(o=>o.Status,(sbyte?)1).Update();

    db.Insert(new Orgvehicles{Organization=otherOrg,Number=number.ToLowerInvariant(),Model="adder",Position=1,Rank=2,Components="{}",Dirt=0,Petrol=100});
    Check(Sell()==null&&Unchanged(),"cross-org canonical duplicate refuses");db.Orgvehicles.Where(v=>v.Organization==otherOrg&&v.Number==number.ToLowerInvariant()).Delete();
    db.Insert(new Orgvehicles{Organization=org,Number=number,Model="adder",Position=0,Rank=2,Components="{}",Dirt=0,Petrol=100});
    Check(Sell()==null&&db.Orgvehicles.Count(v=>v.Organization==org&&v.Number==number)==2,"same exact duplicate refuses without deletion");
    db.Orgvehicles.Where(v=>v.Organization==org&&v.Number==number).Delete();db.Insert(vehicle);
    db.Insert(new Orgvehicles{Organization=org,Number="OGV003A",Model="neon",Position=0,Rank=0,Components="{}",Dirt=0,Petrol=100});
    Check(Sell()==null&&Unchanged(),"same organization duplicate slot refuses");db.Orgvehicles.Where(v=>v.Organization==org&&v.Number=="OGV003A").Delete();

    db.Orgvehicles.Where(v=>v.Organization==org&&v.Number==number).Set(v=>v.Rank,1).Update();Check(Sell()==null&&Unchanged(),"vehicle rank stale");db.Orgvehicles.Where(v=>v.Organization==org&&v.Number==number).Set(v=>v.Rank,2).Update();
    int ticket=db.InsertWithInt32Identity(new Vehicletickets{VehAutoId=0,VehNumber=number,HolderAutoId=org,HolderName="TestOrg",Model="adder",PolicAutoId=actor,PolicName="Org_Seller",Text="",Link="",Time=now,Price=100,Type=1});
    Check(Sell()==null&&Unchanged(),"outstanding exact organization ticket");db.Vehicleticket.Where(t=>t.AutoId==ticket).Set(t=>t.Toggled,true).Update();
    int item=db.InsertWithInt32Identity(new ItemsData{DataId="vehicle_"+number.ToLowerInvariant(),Location="vehicle",SlotId=0,ItemId=3,ItemCount=1,ItemData=""});
    Check(Sell()==null&&Unchanged()&&db.ItemsData.Any(i=>i.AutoId==item),"nonempty canonical alias trunk rejected");db.ItemsData.Where(i=>i.AutoId==item).Delete();
    int plate=db.InsertWithInt32Identity(new ItemsData{DataId="char_"+actor,Location="inventory",SlotId=0,ItemId=272,ItemCount=1,ItemData=number});
    Check(Sell()==null&&Unchanged(),"physical plate conflict rejected");db.ItemsData.Where(i=>i.AutoId==plate).Delete();
    int personal=db.InsertWithInt32Identity(new Vehicles{Number=number,Holder="Other_Personal",Model="adder",Health=100,Fuel=50,Components="{}",Tag=""});
    Check(Sell()==null&&Unchanged(),"personal vehicle registry plate conflict rejected");db.Vehicles.Where(v=>v.AutoId==personal).Delete();
    Check(PayoutStore.Enqueue(db,source,actor,500,false,"government organization vehicle sale")!=null&&Sell()==null&&
        db.Orgvehicles.Any(v=>v.Organization==org&&v.Number==number),"preexisting source receipt rejects destructive replay");
    db.GetTable<PayoutRow>().Where(r=>r.Source==source).Delete();
    Check(Unchanged(),"valid fixture restored before payout fault");
    db.Execute($"CREATE TRIGGER {trigger} BEFORE INSERT ON system_payouts FOR EACH ROW BEGIN IF NEW.source='{source}' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='org gov payout failure'; END IF; END");
    bool failed=false;try{Sell();}catch(Exception){failed=true;}
    Check(failed&&Unchanged(),"payout fault rolls back org asset");
    db.Execute($"DROP TRIGGER {trigger}");
    var races=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{using var conn=new ServerBD("MainDB");return OrgVehicleGovSaleStore.Release(conn,s,operation);})));
    Check(races.Count(r=>r!=null)==1&&db.Orgvehicles.Count(v=>v.Organization==org&&v.Number==number)==0&&db.Orgvehicles.Any(v=>v.Organization==otherOrg&&v.Number==other)&&
        db.Characters.Single(c=>c.Uuid==actor).Money==100,"concurrent organization sale creates one payout, removes only selected row");
    Check(Sell()==null&&PayoutStore.SettleWallet(db,source,actor,100).Applied&&!PayoutStore.SettleWallet(db,source,actor,600).Applied&&
        db.Characters.Single(c=>c.Uuid==actor).Money==600,"authorized actor proceeds settle once");
    Console.WriteLine($"{checks} organization government vehicle checks passed.");
}
finally
{
    db.Execute($"DROP TRIGGER IF EXISTS {trigger}");
    db.GetTable<PayoutRow>().Where(r=>r.Source==source).Delete();
    db.GetTable<InventoryTradeRow>().Where(r=>r.Id==trade).Delete();
    db.Vehicles.Where(v=>v.Number==number&&v.Holder=="Other_Personal").Delete();
    db.Vehicleticket.Where(t=>t.Type==1&&t.HolderAutoId==org).Delete();
    db.ItemsData.Where(i=>i.DataId=="vehicle_"+number.ToLowerInvariant()||i.DataId=="char_"+actor).Delete();
    db.Orgvehicles.Where(v=>v.Organization==org||v.Organization==otherOrg).Delete();
    db.Orgranks.Where(m=>m.Uuid==actor).Delete();
    db.Organizations.Where(o=>o.Organization==org||o.Organization==otherOrg).Delete();
    db.Accounts.Where(a=>a.Login==tag).Delete();db.Characters.Where(c=>c.Uuid==actor).Delete();
}
