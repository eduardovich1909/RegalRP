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
using var db=new ServerBD("MainDB");var now=DateTime.Now;string tag="HI"+Guid.NewGuid().ToString("N")[..8];
var ids=new List<int>();var logins=new List<string>();
(int id,string login,string name) Actor(string last)
{
    string login=tag+last;
    db.Execute("INSERT INTO characters(firstname,lastname,money,SelectedQuest,biz,demorgan,adminlvl) VALUES (@first,@last,1000,'','[]',0,0)",new DataParameter("first",tag),new DataParameter("last",last));
    int id=db.Execute<int>("SELECT LAST_INSERT_ID()");ids.Add(id);logins.Add(login);
    db.Insert(new Accounts{Login=login,Email=login+"@example.invalid",Password="test",Hwid=login,Ip="127.0.0.1",Socialclub=login,Vipdate=now,Promocodes="[]",Bonuscodes="[]",Character1=id,Character2=-1,Character3=-2,Characters=$"[{id},-2,-2,-2,-2,-2]",@case="[0,0,0]",SubscribeEndTime=now,SubscribeTime=now,CollectionGifts="[]",ReceivedAward="[]",Unique="packages_0_0",ExitDate=now,Ga="",Redbucks=100});
    return (id,login,tag+"_"+last);
}
var owner=Actor("Owner");var second=Actor("Second");var guest=Actor("Guest");var other=Actor("Other");
int house1=17000000+owner.id,house2=17000000+second.id,garage1=18000000+owner.id,garage2=18000000+second.id;
foreach(var g in new[]{garage1,garage2})db.Insert(new Garages{Id=g,Type=0,Upgraded=-1,Position="{}",Rotation="{}",CarSlots="{}"});
db.Insert(new Houses{Id=house1.ToString(),Owner=owner.name,Type=0,Position="{}",Price=10000,Locked=1,Garage=garage1,Bank=0,Roommates="{}"});
db.Insert(new Houses{Id=house2.ToString(),Owner=second.name,Type=0,Position="{}",Price=10000,Locked=1,Garage=garage2,Bank=0,Roommates="{}"});
HouseInviteQuote Q((int id,string login,string name) host,(int id,string login,string name) target,int house,int garage)=>new HouseInviteQuote{Owner=host.id,OwnerLogin=host.login,OwnerName=host.name,Guest=target.id,GuestLogin=target.login,GuestName=target.name,House=house,Garage=garage,Type=0,AdminLevel=0,Epoch=10,Rooms="{}"};
var q=Q(owner,guest,house1,garage1);Guid op=Guid.NewGuid();
HouseInviteReceipt Join()=>HouseInviteStore.Join(db,q,op,now);
bool Empty()=>db.Houses.Where(x=>x.Id==house1.ToString()||x.Id==house2.ToString()).All(x=>x.Roommates=="{}");
try
{
    Check(HouseInviteStore.Valid(q)&&HouseInviteStore.Plan(q,now)!=null,"valid exact owner and guest");
    q.Guest=owner.id;Check(Join()==null&&Empty(),"self-invite denied");q.Guest=guest.id;
    q.GuestLogin=other.login;Check(Join()==null&&Empty(),"wrong guest account denied");q.GuestLogin=guest.login;
    q.OwnerName=second.name;Check(Join()==null&&Empty(),"wrong owner identity denied");q.OwnerName=owner.name;
    db.Houses.Where(x=>x.Id==house1.ToString()).Set(x=>x.Owner,second.name).Update();Check(Join()==null,"stale house owner denies invite");db.Houses.Where(x=>x.Id==house1.ToString()).Set(x=>x.Owner,owner.name).Update();
    db.Houses.Where(x=>x.Id==house2.ToString()).Set(x=>x.Owner,guest.name).Update();Check(Join()==null,"guest already owns property");
    db.Houses.Where(x=>x.Id==house2.ToString()).Set(x=>x.Owner,guest.name.ToLowerInvariant()).Update();Check(Join()==null,"guest owner alias under binary collation denied");
    db.Houses.Where(x=>x.Id==house2.ToString()).Set(x=>x.Owner,second.name).Update();
    string alias=System.Text.Json.JsonSerializer.Serialize(new Dictionary<string,object>{{guest.name.ToLowerInvariant(),new{isPark=false}}});
    db.Houses.Where(x=>x.Id==house2.ToString()).Set(x=>x.Roommates,alias).Update();Check(Join()==null,"guest already resident case alias denied");db.Houses.Where(x=>x.Id==house2.ToString()).Set(x=>x.Roommates,"{}").Update();
    string fault=tag+"_fail";db.Execute($"CREATE TRIGGER `{fault}` BEFORE INSERT ON house_invite_receipts FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fail'");
    try{bool failed=false;try{Join();}catch{failed=true;}Check(failed&&Empty(),"receipt failure rolls back residence");}finally{db.Execute($"DROP TRIGGER IF EXISTS `{fault}`");}
    var q2=Q(second,guest,house2,garage2);
    var race=await Task.WhenAll(Task.Run(()=>{using var d=new ServerBD("MainDB");return HouseInviteStore.Join(d,q,op,now);}),Task.Run(()=>{using var d=new ServerBD("MainDB");return HouseInviteStore.Join(d,q2,Guid.NewGuid(),now);}));
    Check(race.Count(x=>x!=null)==1,"competing hosts invite same exact guest only once");
    var r=race.Single(x=>x!=null);var win=r.House==house1?q:q2;
    Check(StateHousePurchaseStore.TryReadResidence(db,guest.name,out var residence)&&residence.HouseId==r.House&&StateHousePurchaseStore.ParseRoommates(residence.Roommates).Count==1,"exact guest belongs to one house");
    Check(!HouseInviteStore.Reconcile(db,new HouseInviteReceipt{Operation=r.Operation,Guest=r.Guest,House=r.House}),"incomplete receipt cannot acknowledge");
    var cache=Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string,ResidentCache>>(r.AfterRooms);
    Check(cache!=null&&OrgVehicleGovSaleStore.JsonEqual(r.AfterRooms,Newtonsoft.Json.JsonConvert.SerializeObject(cache)),"actual runtime JSON date and flags round trip");
    string exactAfter=r.AfterRooms;r.AfterRooms="{}";Check(!HouseInviteStore.Reconcile(db,r),"tampered exact membership rejects ACK");r.AfterRooms=exactAfter;
    Check(HouseInviteStore.Reconcile(db,r),"exact membership receipt ACK");
    var next=Q(r.House==house1?owner:second,other,r.House,win.Garage);next.Rooms=r.AfterRooms;
    Check(HouseInviteStore.Join(db,next,Guid.NewGuid(),now)==null,"original residence cap retained");
    next.AdminLevel=9;Check(HouseInviteStore.Join(db,next,Guid.NewGuid(),now)==null,"forged senior admin cap bypass denied");
    db.Characters.Where(x=>x.Uuid==next.Owner).Set(x=>x.Adminlvl,9).Update();
    var admin=HouseInviteStore.Join(db,next,Guid.NewGuid(),now);
    Check(admin!=null&&StateHousePurchaseStore.ParseRoommates(admin.AfterRooms).Count==2&&HouseInviteStore.Reconcile(db,admin),"actual senior admin original cap bypass retained");
    db.Houses.Where(x=>x.Id==r.House.ToString()).Set(x=>x.Roommates,win.Rooms).Update();
    db.Characters.Where(x=>x.Uuid==next.Owner).Set(x=>x.Adminlvl,0).Update();
    Check(HouseInviteStore.Join(db,win,Guid.ParseExact(r.Operation,"N"),now)==null,"old durable invitation cannot replay after move-out");
    Console.WriteLine($"{checks} house invitation database checks passed.");
}
finally
{
    db.GetTable<HouseInviteReceipt>().Where(x=>ids.Contains(x.Owner)||ids.Contains(x.Guest)).Delete();
    db.Houses.Where(x=>x.Id==house1.ToString()||x.Id==house2.ToString()).Delete();db.Garages.Where(x=>x.Id==garage1||x.Id==garage2).Delete();
    db.Accounts.Where(x=>logins.Contains(x.Login)).Delete();db.Characters.Where(x=>ids.Contains(x.Uuid)).Delete();
}

sealed class ResidentCache { public bool isFurniture{get;set;} public bool isPark{get;set;} public DateTime Date{get;set;} }
