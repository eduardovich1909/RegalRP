using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
 public sealed class GarageUpgradeQuote
 {
    public HouseUpgradeQuote Property;
    public int BaseType,Upgrade,Current,Next,Price;
    public bool Donate;
    public string Slots,Rooms;
    public GarageUpgradeQuote Copy()=>new GarageUpgradeQuote{Property=Property.Copy(),BaseType=BaseType,Upgrade=Upgrade,Current=Current,Next=Next,Price=Price,Donate=Donate,Slots=Slots,Rooms=Rooms};
 }
 public sealed class GarageUpgradeCar
 {
    public int Id,Native; // 0 absent, 1 existing outdoor personal, 2 exact interior garage
    public bool Ticketed,Normalize;
 }
 public sealed class GarageUpgradeSnapshot
 {
    public GarageUpgradeQuote Quote;
    public int Cash,Rb;
    public HouseSaleCar[] Cars;
    public GarageUpgradeCar[] Order;
 }
 public sealed class GarageUpgradePlan
 {
    public Dictionary<int,int> Slots;
    public int[] Move,Spawn,Normalize;
 }
 public sealed class GarageUpgradeCarProof
 {
    public int Id{get;set;}
    public string Owner{get;set;}
    public string Number{get;set;}
    public string Model{get;set;}
    public int KeyNum{get;set;}
    public int Slot{get;set;}
 }
 [Table("garage_upgrade_receipts")]
 public sealed class GarageUpgradeReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("owner")] public string Owner{get;set;}
    [Column("house_id")] public int House{get;set;}
    [Column("house_type")] public int HouseType{get;set;}
    [Column("market_price")] public int MarketPrice{get;set;}
    [Column("bank_id")] public int Bank{get;set;}
    [Column("garage_id")] public int Garage{get;set;}
    [Column("healkit")] public bool Healkit{get;set;}
    [Column("alarm")] public bool Alarm{get;set;}
    [Column("base_type")] public int BaseType{get;set;}
    [Column("upgrade_before")] public int UpgradeBefore{get;set;}
    [Column("grade_after")] public int GradeAfter{get;set;}
    [Column("donate")] public bool Donate{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("rb_before")] public int RbBefore{get;set;}
    [Column("rb_after")] public int RbAfter{get;set;}
    [Column("slots_before")] public string SlotsBefore{get;set;}
    [Column("slots_after")] public string SlotsAfter{get;set;}
    [Column("rooms")] public string Rooms{get;set;}
    [Column("car_proof")] public string CarProof{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public sealed class GarageUpgradeResult
 {
    public GarageUpgradeReceipt Receipt;
    public GarageUpgradePlan Plan;
 }
 public static class GarageUpgradeStore
 {
    // -2 denotes unavailable. -1 is the actual legacy one-space exterior grade.
    public static int Next(int current)=>current>=-1&&current<=4?current+1:current==5?7:current==7||current==8?current+1:-2;
    public static bool Donate(int next)=>next>=7&&next<=9;
    public static string[] Residents(GarageUpgradeQuote q)
    {
        if(q?.Property==null||string.IsNullOrWhiteSpace(q.Rooms))return null;
        try
        {
            using var d=JsonDocument.Parse(q.Rooms);if(d.RootElement.ValueKind!=JsonValueKind.Object)return null;
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){q.Property.Owner};var result=new List<string>{q.Property.Owner};
            foreach(var p in d.RootElement.EnumerateObject()){if(string.IsNullOrWhiteSpace(p.Name)||p.Value.ValueKind!=JsonValueKind.Object||!names.Add(p.Name))return null;result.Add(p.Name);}
            return result.ToArray();
        }catch(JsonException){return null;}
    }
    public static bool Valid(GarageUpgradeQuote q)=>q!=null&&HouseUpgradeStore.Context(q.Property)&&q.Property.Action==3&&q.Property.Garage>0&&
        HouseSaleStore.Capacity(q.BaseType)>0&&q.Current==(q.Upgrade==-1?q.BaseType:q.Upgrade)&&q.Next==Next(q.Current)&&q.Next>=0&&HouseSaleStore.Capacity(q.Next)>HouseSaleStore.Capacity(q.Current)&&q.Price>=0&&q.Donate==Donate(q.Next)&&Residents(q)!=null&&AdminClearVehicleStore.ParseSlots(q.Slots)!=null;
    public static bool Same(GarageUpgradeQuote a,GarageUpgradeQuote b)=>Valid(a)&&Valid(b)&&a.Property.Actor==b.Property.Actor&&a.Property.Login==b.Property.Login&&a.Property.Owner==b.Property.Owner&&a.Property.House==b.Property.House&&a.Property.Type==b.Property.Type&&a.Property.MarketPrice==b.Property.MarketPrice&&a.Property.Bank==b.Property.Bank&&a.Property.Garage==b.Property.Garage&&a.Property.Epoch==b.Property.Epoch&&a.Property.Healkit==b.Property.Healkit&&a.Property.Alarm==b.Property.Alarm&&
        a.BaseType==b.BaseType&&a.Upgrade==b.Upgrade&&a.Current==b.Current&&a.Next==b.Next&&a.Price==b.Price&&a.Donate==b.Donate&&OrgVehicleGovSaleStore.JsonEqual(a.Slots,b.Slots)&&OrgVehicleGovSaleStore.JsonEqual(a.Rooms,b.Rooms);
    public static bool Debit(GarageUpgradeQuote q,int cash,int rb,out int afterCash,out int afterRb)
    {
        afterCash=cash;afterRb=rb;if(!Valid(q)||cash<0||rb<0)return false;
        if(q.Donate){if(rb<q.Price)return false;afterRb-=q.Price;}else{if(cash<q.Price)return false;afterCash-=q.Price;}return true;
    }
    public static GarageUpgradePlan Plan(GarageUpgradeSnapshot s)
    {
        if(s==null||!Valid(s.Quote)||s.Cars==null||s.Order==null||s.Cars.Any(x=>x==null||x.Id<=0||x.KeyNum<0||PurchaseStore.CanonicalPlate(x.Number)==null||string.IsNullOrWhiteSpace(x.Model))||s.Order.Any(x=>x==null||x.Native<0||x.Native>2))return null;
        var q=s.Quote;var names=Residents(q);var ids=s.Cars.Select(x=>x.Id).ToArray();
        if(ids.Distinct().Count()!=ids.Length||s.Cars.Select(x=>PurchaseStore.CanonicalPlate(x.Number)).Distinct().Count()!=ids.Length||!ids.OrderBy(x=>x).SequenceEqual(s.Order.Select(x=>x.Id).OrderBy(x=>x))||s.Cars.Any(x=>!names.Contains(x.Owner)))return null;
        var old=AdminClearVehicleStore.ParseSlots(q.Slots);if(old==null||old.Values.Distinct().Count()!=old.Count)return null;int cap=HouseSaleStore.Capacity(q.Next);
        // Drop only dangling/non-resident slot references; never delete the
        // actual vehicle. Valid existing reservations retain exact slot IDs.
        var slots=old.Where(x=>ids.Contains(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
        if(slots.Keys.Any(x=>x<0||x>=cap))return null;
        var move=new List<int>();var spawn=new List<int>();var normalize=new List<int>();
        foreach(var entry in s.Order)
        {
            var car=s.Cars.Single(x=>x.Id==entry.Id);bool assigned=slots.ContainsValue(entry.Id);
            if(entry.Native==2)
            {
                if(!assigned||entry.Ticketed||q.Current==-1||q.Current==6)return null;move.Add(entry.Id);
                if(!string.IsNullOrEmpty(car.Position)||!string.IsNullOrEmpty(car.Rotation))normalize.Add(entry.Id);
                continue;
            }
            if(entry.Native==1||entry.Ticketed)continue;
            if(entry.Normalize&&(!assigned||string.IsNullOrEmpty(car.Position)||q.Current==-1||q.Current==6))return null;
            if(!string.IsNullOrEmpty(car.Position)&&!entry.Normalize)continue; // existing saved outdoor location retained
            if(!assigned)
            {
                if(car.Owner!=q.Property.Owner)continue;
                int key=Enumerable.Range(0,cap).FirstOrDefault(x=>!slots.ContainsKey(x));
                if(slots.ContainsKey(key))continue;
                slots[key]=car.Id;
            }
            spawn.Add(car.Id);if(!string.IsNullOrEmpty(car.Position)||!string.IsNullOrEmpty(car.Rotation))normalize.Add(car.Id);
        }
        return new GarageUpgradePlan{Slots=slots,Move=move.ToArray(),Spawn=spawn.ToArray(),Normalize=normalize.ToArray()};
    }
    public static HouseSaleCar[] ReadCars(ServerBD db,GarageUpgradeQuote q,Func<string,bool> isAir)
    {
        var names=Residents(q);if(db==null||names==null||isAir==null)return null;
        var rows=db.Vehicles.Where(x=>names.Contains(x.Holder)).ToList();
        if(rows.Any(x=>!names.Contains(x.Holder)))return null;
        return rows.Where(x=>!isAir(x.Model)).Select(Car).OrderBy(x=>x.Id).ToArray();
    }
    private static HouseSaleCar Car(Vehicles v)=>new HouseSaleCar{Id=v.AutoId,Owner=v.Holder,Number=v.Number,Model=v.Model,KeyNum=v.Keynum,Position=v.Position,Rotation=v.Rotation};
    public static bool SameCar(HouseSaleCar a,HouseSaleCar b)=>a!=null&&b!=null&&a.Id==b.Id&&a.Owner==b.Owner&&a.Number==b.Number&&a.Model==b.Model&&a.KeyNum==b.KeyNum&&(a.Position??"")== (b.Position??"")&&(a.Rotation??"")== (b.Rotation??"");
    public static bool HasPending(ServerBD db,int actor,int house,int garage,string login=null)=>db==null||db.GetTable<GarageUpgradeReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.House==house||x.Garage==garage||login!=null&&x.Login==login));
    private static bool PendingCar(ServerBD db,int actor,int id,string plate)=>StationFuelStore.HasPending(db,actor,MechanicTargetKind.Personal,id,0,plate)||GasCanStore.HasPending(db,actor,MechanicTargetKind.Personal,id,0,plate)||VehicleRepairStore.HasPending(db,actor,id,plate)||VehicleEvacStore.HasPending(db,actor,id,plate)||GovernmentStationFuelStore.HasPending(db,actor,plate)||
        db.GetTable<VehicleTuningReceipt>().Any(x=>!x.Published&&(x.VehicleId==id||x.Actor==actor))||db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&(x.VehicleId==id||x.Buyer==actor||x.Seller==actor));
    public static GarageUpgradeResult Buy(ServerBD db,GarageUpgradeSnapshot s,Guid operation,Func<string,bool> isAir,DateTime now)
    {
        if(db==null||s==null||operation==Guid.Empty||isAir==null||!Debit(s.Quote,s.Cash,s.Rb,out int cash,out int rb))return null;
        var plan=Plan(s);if(plan==null)return null;var q=s.Quote;var p=q.Property;string login=PurchaseStore.ExactAccount(db,p.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;var account=accounts.Single();
        if(!PropertySaleRules.AccountOwns(account,p.Actor)||account.Redbucks!=s.Rb)return null;
        var chars=db.Characters.Where(x=>x.Uuid==p.Actor&&!x.IsDelete&&x.Money==s.Cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=p.Owner||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==p.Actor||x.Second==p.Actor))||!HouseUpgradeStore.LockHouse(db,p,out var houses)||!OrgVehicleGovSaleStore.JsonEqual(houses.Single().Roommates,q.Rooms)||db.Houses.Count(x=>x.Garage==p.Garage)!=1)return null;
        if(HasPending(db,p.Actor,p.House,p.Garage,login)||db.GetTable<GarageUpgradeReceipt>().Any(x=>x.Operation==operation.ToString("N"))||
            db.GetTable<PersonalShowroomReceipt>().Any(x=>!x.Published&&(x.Actor==p.Actor||x.GarageId==p.Garage))||db.GetTable<PersonalDealerReceipt>().Any(x=>!x.Published&&(x.Actor==p.Actor||x.GarageId==p.Garage)))return null;
        var garages=db.Garages.Where(x=>x.Id==p.Garage);if(garages.Set(x=>x.CarSlots,x=>x.CarSlots).Update()!=1)return null;var g=garages.Single();
        if(g.Type!=q.BaseType||g.Upgraded!=q.Upgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.Slots))return null;
        var actual=ReadCars(db,q,isAir);var expected=s.Cars.OrderBy(x=>x.Id).ToArray();if(actual==null||actual.Length!=expected.Length||!actual.Zip(expected,SameCar).All(x=>x))return null;
        var affected=plan.Move.Concat(plan.Spawn).ToHashSet();
        foreach(var v in expected)
        {
            var rows=db.Vehicles.Where(x=>x.AutoId==v.Id);if(rows.Set(x=>x.Holder,x=>x.Holder).Update()!=1||!SameCar(v,Car(rows.Single())))return null;
            var action=s.Order.Single(x=>x.Id==v.Id);
            bool ticketed=db.Vehicleticket.Any(x=>x.Type==0&&x.VehAutoId==v.Id&&x.IsEvac&&!x.Toggled);if(ticketed!=action.Ticketed)return null;
            if(!affected.Contains(v.Id))continue;
            string plate=PurchaseStore.CanonicalPlate(v.Number);
            if(!PurchaseStore.AcquirePlateMutex(db,plate)||PurchaseStore.CountPlateVehicles(db,plate)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||PendingCar(db,p.Actor,v.Id,plate)||db.Auctions.Any(x=>x.Type==2&&x.ElementId==v.Id&&!x.IsEnd))return null;
            // Slots in an unrelated garage are never silently stolen.
            foreach(var garageRow in db.Garages.Where(x=>x.Id!=p.Garage).Select(x=>x.CarSlots).ToArray()){var other=AdminClearVehicleStore.ParseSlots(garageRow);if(other==null||other.ContainsValue(v.Id))return null;}
            if(plan.Normalize.Contains(v.Id)&&rows.Set(x=>x.Position,(string)null).Set(x=>x.Rotation,(string)null).Update()!=1)throw new InvalidOperationException("Garage vehicle position changed.");
        }
        string after=AdminClearVehicleStore.SerializeSlots(plan.Slots);
        if(garages.Set(x=>x.Upgraded,q.Next).Set(x=>x.CarSlots,after).Update()!=1||chars.Set(x=>x.Money,cash).Update()!=1||RbHistoryStore.Label(db,login,s.Rb,rb,RbHistoryStore.Garage,()=>accounts.Set(x=>x.Redbucks,rb).Update())!=1)throw new InvalidOperationException("Garage upgrade exact state changed.");
        var proof=s.Cars.Where(x=>affected.Contains(x.Id)).Select(x=>new GarageUpgradeCarProof{Id=x.Id,Owner=x.Owner,Number=x.Number,Model=x.Model,KeyNum=x.KeyNum,Slot=plan.Slots.Single(z=>z.Value==x.Id).Key}).OrderBy(x=>x.Id).ToArray();
        var r=new GarageUpgradeReceipt{Operation=operation.ToString("N"),Actor=p.Actor,Login=login,Owner=p.Owner,House=p.House,HouseType=p.Type,MarketPrice=p.MarketPrice,Bank=p.Bank,Garage=p.Garage,Healkit=p.Healkit,Alarm=p.Alarm,BaseType=q.BaseType,UpgradeBefore=q.Upgrade,GradeAfter=q.Next,Donate=q.Donate,Price=q.Price,CashBefore=s.Cash,CashAfter=cash,RbBefore=s.Rb,RbAfter=rb,SlotsBefore=q.Slots,SlotsAfter=after,Rooms=q.Rooms,CarProof=JsonSerializer.Serialize(proof),Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Garage upgrade receipt failed.");tx.Commit();return new GarageUpgradeResult{Receipt=r,Plan=plan};
    }
    public static bool MarkPublished(ServerBD db,GarageUpgradeReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<GarageUpgradeReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Owner==r.Owner&&x.House==r.House&&x.HouseType==r.HouseType&&x.MarketPrice==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage&&x.Healkit==r.Healkit&&x.Alarm==r.Alarm&&x.BaseType==r.BaseType&&x.UpgradeBefore==r.UpgradeBefore&&x.GradeAfter==r.GradeAfter&&x.Donate==r.Donate&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.SlotsBefore==r.SlotsBefore&&x.SlotsAfter==r.SlotsAfter&&x.Rooms==r.Rooms&&x.CarProof==r.CarProof&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,GarageUpgradeReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login&&x.Redbucks==r.RbAfter);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Owner)return false;
        var houses=db.Houses.Where(x=>x.Id==r.House.ToString()&&x.Owner==r.Owner&&x.Type==r.HouseType&&x.Price==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage);
        if(houses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var h=houses.Single();if(h.Owner!=r.Owner||h.Alarm!=(r.Alarm?1:0)||(h.Healkit??0)!=(r.Healkit?1:0)||!OrgVehicleGovSaleStore.JsonEqual(h.Roommates,r.Rooms))return false;
        var garages=db.Garages.Where(x=>x.Id==r.Garage&&x.Type==r.BaseType&&x.Upgraded==r.GradeAfter);
        if(garages.Set(x=>x.CarSlots,x=>x.CarSlots).Update()!=1||!OrgVehicleGovSaleStore.JsonEqual(garages.Single().CarSlots,r.SlotsAfter))return false;
        var slots=AdminClearVehicleStore.ParseSlots(r.SlotsAfter);GarageUpgradeCarProof[] proof;
        try{proof=JsonSerializer.Deserialize<GarageUpgradeCarProof[]>(r.CarProof);}catch(JsonException){return false;}
        if(slots==null||proof==null||proof.Any(x=>x==null)||proof.Select(x=>x.Id).Distinct().Count()!=proof.Length)return false;
        var residentNames=Residents(new GarageUpgradeQuote{Property=new HouseUpgradeQuote{Owner=r.Owner},Rooms=r.Rooms});
        if(residentNames==null)return false;
        foreach(int vehicleId in slots.Values)
        {
            var v=db.Vehicles.SingleOrDefault(x=>x.AutoId==vehicleId);if(v==null||!residentNames.Contains(v.Holder))return false;
        }
        foreach(var x in proof.OrderBy(x=>x.Id))
        {
            if(!slots.TryGetValue(x.Slot,out int id)||id!=x.Id)return false;
            var rows=db.Vehicles.Where(v=>v.AutoId==x.Id&&v.Holder==x.Owner&&v.Number==x.Number&&v.Model==x.Model&&v.Keynum==x.KeyNum);
            if(rows.Set(v=>v.Holder,v=>v.Holder).Update()!=1)return false;var row=rows.Single();
            if(!string.IsNullOrEmpty(row.Position)||!string.IsNullOrEmpty(row.Rotation)||row.Number!=x.Number||row.Holder!=x.Owner||row.Model!=x.Model)return false;
        }
        if(!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
