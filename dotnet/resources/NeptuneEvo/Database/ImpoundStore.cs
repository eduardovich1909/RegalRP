using System;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class ImpoundQuote
    {
        public int Actor,Cash,HouseId=-1,GarageId,BaseType,Upgrade,Slot=-1,Dimension,Destination,Fuel,Health;
        public float Dirt;
        public string Login,Name,HomeOwner,Rooms,Slots,Position,Rotation;
        public Vehicletickets Ticket;
        public AdminClearVehicleSnapshot Car;
        public OrgVehicleGovSaleSnapshot Org;
    }
    [Table("impound_receipts")]
    public sealed class ImpoundReceipt
    {
        [Column("operation"),PrimaryKey] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login")] public string Login{get;set;}
        [Column("name")] public string Name{get;set;}
        [Column("ticket_id")] public int TicketId{get;set;}
        [Column("type")] public int Type{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("holder")] public string Holder{get;set;}
        [Column("asset_key")] public int Key{get;set;}
        [Column("slot")] public int Slot{get;set;}
        [Column("garage_id")] public int GarageId{get;set;}
        [Column("house_id")] public int HouseId{get;set;}
        [Column("dimension")] public int Dimension{get;set;}
        [Column("destination")] public int Destination{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("fuel")] public int Fuel{get;set;}
        [Column("health")] public int Health{get;set;}
        [Column("dirt")] public float Dirt{get;set;}
        [Column("position")] public string Position{get;set;}
        [Column("rotation")] public string Rotation{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class ImpoundStore
    {
        public static bool WillRelease(bool isEvac,int otherEvac)=>isEvac&&otherEvac==0;
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&Math.Abs(value)<=100000f;
        public static uint ModelHash(string model)
        {
            uint hash=0;foreach(char c in (model??"").ToLowerInvariant()){hash+=(byte)c;hash+=hash<<10;hash^=hash>>6;}hash+=hash<<3;hash^=hash>>11;hash+=hash<<15;return hash;
        }
        public static bool ModelMatches(string model,string ticketModel)=>!string.IsNullOrWhiteSpace(model)&&
            (string.Equals(model,ticketModel,StringComparison.OrdinalIgnoreCase)||uint.TryParse(ticketModel,out uint value)&&value==ModelHash(model));
        private static bool Vector(string raw)
        {
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>80)return false;
            try{using var doc=JsonDocument.Parse(raw);return doc.RootElement.ValueKind==JsonValueKind.Object&&new[]{"x","y","z"}.All(key=>doc.RootElement.TryGetProperty(key,out var v)&&v.TryGetSingle(out float n)&&Finite(n));}
            catch(JsonException){return false;}
        }
        public static bool SameTicket(Vehicletickets a,Vehicletickets b)=>a!=null&&b!=null&&a.AutoId==b.AutoId&&a.Type==b.Type&&a.VehAutoId==b.VehAutoId&&a.VehNumber==b.VehNumber&&a.Model==b.Model&&a.HolderAutoId==b.HolderAutoId&&a.HolderName==b.HolderName&&a.PolicAutoId==b.PolicAutoId&&a.PolicName==b.PolicName&&a.Text==b.Text&&a.Link==b.Link&&a.Time.Ticks/TimeSpan.TicksPerSecond==b.Time.Ticks/TimeSpan.TicksPerSecond&&a.Price==b.Price&&a.IsEvac==b.IsEvac&&!a.Toggled&&!b.Toggled;
        public static bool Valid(ImpoundQuote q)
        {
            var t=q?.Ticket;if(q==null||q.Actor<=0||string.IsNullOrWhiteSpace(q.Login)||string.IsNullOrWhiteSpace(q.Name)||t==null||t.AutoId<=0||t.Price<=0||q.Cash<t.Price||t.Toggled||PurchaseStore.CanonicalPlate(t.VehNumber)==null||q.Fuel<0||q.Fuel>500||!Finite(q.Dirt)||q.Dirt<0||q.Dirt>15||q.Health<0||q.Health>1000||q.Destination<0||q.Destination>3)return false;
            if(q.Destination!=0&&(!t.IsEvac||q.Health<=0||!Vector(q.Position)||!Vector(q.Rotation)))return false;
            if(t.Type==0)
                return q.Org==null&&q.Car!=null&&q.Car.Id>0&&q.Car.Id==t.VehAutoId&&q.Car.Number==t.VehNumber&&ModelMatches(q.Car.Model,t.Model)&&!string.IsNullOrWhiteSpace(q.Car.Owner)&&(!t.IsEvac||t.HolderName==q.Car.Owner)&&
                    (q.Destination==0||q.Destination==1&&q.Dimension==0||q.Destination==2&&q.Dimension>0&&(q.Upgrade==-1?q.BaseType:q.Upgrade)>=0&&(q.Upgrade==-1?q.BaseType:q.Upgrade)!=6&&q.HouseId>=0&&q.GarageId>0&&q.Slot>=0&&q.Slot<HouseSaleStore.Capacity(q.Upgrade==-1?q.BaseType:q.Upgrade)&&AdminClearVehicleStore.ParseSlots(q.Slots)?.TryGetValue(q.Slot,out int id)==true&&id==q.Car.Id);
            return t.Type==1&&q.Car==null&&OrgEvacStore.Context(q.Org)&&q.Org.Uuid==q.Actor&&q.Org.ActorName==q.Name&&q.Org.Login==q.Login&&t.VehAutoId==0&&t.HolderAutoId==q.Org.OrgId&&t.VehNumber==q.Org.Number&&ModelMatches(q.Org.Model,t.Model)&&
                (q.Destination==0||q.Destination==3&&q.Slot==q.Org.Slot&&q.Dimension==500000L+q.Org.OrgId);
        }
        public static bool HasPending(ServerBD db,int actor,int vehicle,int org,string plate)=>db==null||db.GetTable<ImpoundReceipt>().Any(x=>!x.Published&&(x.Actor==actor||vehicle>0&&x.VehicleId==vehicle||x.Plate.ToUpper().Trim()==plate.Trim().ToUpper()));
        private static bool PendingAsset(ServerBD db,ImpoundQuote q,string plate,int id,int org)=>
            StationFuelStore.HasPending(db,q.Actor,id>0?MechanicTargetKind.Personal:MechanicTargetKind.Organization,id,org,plate)||GasCanStore.HasPending(db,q.Actor,id>0?MechanicTargetKind.Personal:MechanicTargetKind.Organization,id,org,plate)||VehicleRepairStore.HasPending(db,q.Actor,id,plate)||VehicleEvacStore.HasPending(db,q.Actor,id,plate)||
            db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&(x.Plate.ToUpper().Trim()==plate||x.Buyer==q.Actor||x.Seller==q.Actor))||db.GetTable<VehicleTuningReceipt>().Any(x=>!x.Published&&(x.Plate.ToUpper().Trim()==plate||x.Actor==q.Actor))||OrgEvacStore.HasPending(db,q.Actor,plate);
        public static ImpoundReceipt Pay(ServerBD db,ImpoundQuote q,Guid operation,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!Valid(q))return null;var t=q.Ticket;string plate=PurchaseStore.CanonicalPlate(t.VehNumber);
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==q.Cash);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==q.Actor||x.Second==q.Actor)))return null;
            int id=q.Car?.Id??0,org=q.Org?.OrgId??0;
            if(q.Car!=null)
            {
                if(t.IsEvac&&t.HolderAutoId>0&&!db.Characters.Any(x=>x.Uuid==t.HolderAutoId&&!x.IsDelete&&x.Firstname+"_"+x.Lastname==q.Car.Owner))return null;
                if(q.Car.Owner!=q.Name||q.Destination==2)
                {
                    var houses=db.Houses.Where(x=>x.Id==q.HouseId.ToString());if(q.HouseId<0||houses.Set(x=>x.Id,x=>x.Id).Update()!=1)return null;
                    var h=houses.Single();var rooms=StateHousePurchaseStore.ParseRoommates(h.Roommates);
                    if(h.Owner!=q.HomeOwner||rooms==null||!OrgVehicleGovSaleStore.JsonEqual(h.Roommates,q.Rooms)||db.Auctions.Any(x=>x.Type==0&&x.ElementId==q.HouseId&&!x.IsEnd)||
                        (q.Name!=h.Owner&&!rooms.ContainsKey(q.Name))||(q.Car.Owner!=h.Owner&&!rooms.ContainsKey(q.Car.Owner)))return null;
                    if(q.Destination==2)
                    {
                        if(h.Garage!=q.GarageId||db.Houses.Count(x=>x.Garage==q.GarageId)!=1||GarageUpgradeStore.HasPending(db,q.Actor,q.HouseId,q.GarageId,login)||HouseUpgradeStore.HasPending(db,q.HouseId,q.Actor))return null;
                        if(q.Car.Owner!=h.Owner&&(!rooms[q.Car.Owner].TryGetProperty("isPark",out var park)||park.ValueKind!=JsonValueKind.True))return null;
                        var garages=db.Garages.Where(x=>x.Id==q.GarageId);if(garages.Set(x=>x.Id,x=>x.Id).Update()!=1)return null;
                        var g=garages.Single();if(g.Type!=q.BaseType||g.Upgraded!=q.Upgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.Slots)||AdminClearVehicleStore.PendingGarageSlot(db,id))return null;
                    }
                }
                if(!PurchaseStore.AcquirePlateMutex(db,plate)||PurchaseStore.CountPlateVehicles(db,plate)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||
                    db.Auctions.Any(x=>x.Type==2&&x.ElementId==id&&!x.IsEnd))return null;
                var car=db.Vehicles.Where(x=>x.AutoId==id);if(car.Set(x=>x.Keynum,x=>x.Keynum).Update()!=1||!AdminClearVehicleStore.Same(car.Single(),q.Car))return null;
            }
            else
            {
                var a=q.Org;var orgs=db.Organizations.Where(x=>x.Organization==org);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var o=orgs.Single();
                if(o.Status!=1||o.OwnerUUID!=a.OwnerUuid||!OrgVehicleGovSaleStore.RankSnapshotMatches(o.Ranks,a.Ranks)||!OrgVehicleGovSaleStore.JsonEqual(o.Departments,a.Departments))return null;
                var members=db.Orgranks.Where(x=>x.Uuid==q.Actor);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return null;var m=members.Single();
                if(m.Id!=org||m.Name!=q.Name||m.Rank!=a.MemberRank||m.Rank<a.VehicleRank||m.DepartmentId!=a.DepartmentId||m.DepartmentRank!=a.DepartmentRank||!m.Date.HasValue||m.Date.Value.Ticks/TimeSpan.TicksPerSecond!=a.Joined.Ticks/TimeSpan.TicksPerSecond||!OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock))return null;
                if(!PurchaseStore.AcquirePlateMutex(db,plate)||PurchaseStore.CountPlateVehicles(db,plate)!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1)return null;
                var cars=db.Orgvehicles.Where(x=>x.Organization==org&&x.Number==a.Number);if(cars.Set(x=>x.Model,x=>x.Model).Update()!=1)return null;var car=cars.Single();
                if(car.Number!=a.Number||car.Model!=a.Model||car.Rank!=a.VehicleRank||car.Position!=a.Slot||db.Orgvehicles.Count(x=>x.Organization==org&&x.Position==a.Slot)!=1)return null;
            }
            if(HasPending(db,q.Actor,id,org,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PendingAsset(db,q,plate,id,org)||db.GetTable<ImpoundReceipt>().Any(x=>x.TicketId==t.AutoId||x.Operation==operation.ToString("N")))return null;
            var tickets=db.Vehicleticket.Where(x=>x.AutoId==t.AutoId&&!x.Toggled);if(tickets.Set(x=>x.AutoId,x=>x.AutoId).Update()!=1||!SameTicket(tickets.Single(),t))return null;
            var remaining=db.Vehicleticket.Where(x=>x.AutoId!=t.AutoId&&!x.Toggled&&x.IsEvac&&x.Type==t.Type&&(id>0?x.VehAutoId==id:x.HolderAutoId==org&&x.VehNumber.ToUpper().Trim()==plate)).Count();
            if(WillRelease(t.IsEvac,remaining)!=(q.Destination!=0))return null;
            if(q.Destination!=0&&q.Car!=null)
            {
                var rows=db.Vehicles.Where(x=>x.AutoId==id);
                if(rows.Set(x=>x.Position,q.Destination==1?q.Position:null).Set(x=>x.Rotation,q.Destination==1?q.Rotation:null).Set(x=>x.Health,q.Health).Set(x=>x.Fuel,q.Fuel).Set(x=>x.Dirt,q.Dirt).Update()!=1)throw new InvalidOperationException("Impound personal asset changed.");
            }
            else if(q.Destination==3)
            {
                var rows=db.Orgvehicles.Where(x=>x.Organization==org&&x.Number==q.Org.Number);
                if(rows.Set(x=>x.Petrol,q.Fuel).Set(x=>x.Dirt,(float?)q.Dirt).Update()!=1)throw new InvalidOperationException("Impound organization asset changed.");
            }
            if(tickets.Set(x=>x.Toggled,true).Update()!=1||chars.Set(x=>x.Money,q.Cash-t.Price).Update()!=1)throw new InvalidOperationException("Impound ticket settlement changed.");
            var r=new ImpoundReceipt{Operation=operation.ToString("N"),Actor=q.Actor,Login=login,Name=q.Name,TicketId=t.AutoId,Type=t.Type,VehicleId=id,OrgId=org,Plate=t.VehNumber,Model=q.Car?.Model??q.Org.Model,Holder=q.Car?.Owner??t.HolderName,Key=q.Car?.KeyNum??q.Org.VehicleRank,Slot=q.Car!=null?q.Slot:q.Org.Slot,GarageId=q.GarageId,HouseId=q.HouseId,Dimension=q.Dimension,Destination=q.Destination,Price=t.Price,CashBefore=q.Cash,CashAfter=q.Cash-t.Price,Fuel=q.Fuel,Health=q.Health,Dirt=q.Dirt,Position=q.Position??"",Rotation=q.Rotation??"",Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Impound receipt insert failed.");tx.Commit();return r;
        }
        private static IQueryable<ImpoundReceipt> Exact(ServerBD db,ImpoundReceipt r)=>db.GetTable<ImpoundReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.TicketId==r.TicketId&&x.Type==r.Type&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&x.Plate==r.Plate&&x.Model==r.Model&&x.Holder==r.Holder&&x.Key==r.Key&&x.Slot==r.Slot&&x.GarageId==r.GarageId&&x.HouseId==r.HouseId&&x.Dimension==r.Dimension&&x.Destination==r.Destination&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.Fuel==r.Fuel&&x.Health==r.Health&&x.Dirt==r.Dirt&&x.Position==r.Position&&x.Rotation==r.Rotation&&x.Created==r.Created);
        private static bool Proof(ServerBD db,ImpoundReceipt r,bool ack)
        {
            if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.CashAfter);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            string plate=PurchaseStore.CanonicalPlate(r.Plate);if(plate==null||!PurchaseStore.AcquirePlateMutex(db,plate))return false;
            var tickets=db.Vehicleticket.Where(x=>x.AutoId==r.TicketId&&x.Toggled&&x.Type==r.Type&&x.VehNumber==r.Plate&&x.Price==r.Price);
            if(tickets.Set(x=>x.AutoId,x=>x.AutoId).Update()!=1)return false;var t=tickets.Single();
            if(t.VehAutoId!=r.VehicleId||r.Type==1&&t.HolderAutoId!=r.OrgId||!ModelMatches(r.Model,t.Model)||r.Destination!=0&&!t.IsEvac)return false;
            if(r.Destination!=0&&db.Vehicleticket.Any(x=>!x.Toggled&&x.IsEvac&&x.Type==r.Type&&(r.VehicleId>0?x.VehAutoId==r.VehicleId:x.HolderAutoId==r.OrgId&&x.VehNumber.ToUpper().Trim()==plate)))return false;
            if(r.Type==0)
            {
                var rows=db.Vehicles.Where(x=>x.AutoId==r.VehicleId&&x.Holder==r.Holder&&x.Number==r.Plate&&x.Model==r.Model&&x.Keynum==r.Key);
                if(rows.Set(x=>x.Keynum,x=>x.Keynum).Update()!=1||PurchaseStore.CountPlateVehicles(db,plate)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0)return false;var car=rows.Single();
                if(r.Destination!=0&&(car.Health!=r.Health||car.Fuel!=r.Fuel||car.Dirt!=r.Dirt||(car.Position??"")!=(r.Destination==1?r.Position:"")||(car.Rotation??"")!=(r.Destination==1?r.Rotation:"")))return false;
                if(r.Destination==2)
                {
                    var h=db.Houses.SingleOrDefault(x=>x.Id==r.HouseId.ToString());var rooms=StateHousePurchaseStore.ParseRoommates(h?.Roommates);
                    if(h==null||h.Garage!=r.GarageId||rooms==null||db.Houses.Count(x=>x.Garage==r.GarageId)!=1||
                        h.Owner!=r.Holder&&(!rooms.TryGetValue(r.Holder,out var resident)||!resident.TryGetProperty("isPark",out var park)||park.ValueKind!=JsonValueKind.True))return false;
                    var g=db.Garages.SingleOrDefault(x=>x.Id==r.GarageId);
                    if(g==null||AdminClearVehicleStore.ParseSlots(g.CarSlots)?.TryGetValue(r.Slot,out int id)!=true||id!=r.VehicleId)return false;
                }
            }
            else
            {
                var rows=db.Orgvehicles.Where(x=>x.Organization==r.OrgId&&x.Number==r.Plate&&x.Model==r.Model&&x.Position==r.Slot&&x.Rank==r.Key);
                if(rows.Set(x=>x.Model,x=>x.Model).Update()!=1||PurchaseStore.CountPlateVehicles(db,plate)!=0||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=1)return false;var car=rows.Single();
                if(r.Destination==3&&(car.Petrol!=r.Fuel||(car.Dirt??0)!=r.Dirt))return false;
            }
            if(ack?Exact(db,r).Set(x=>x.Published,true).Update()!=1:Exact(db,r).Count()!=1)return false;
            tx.Commit();return true;
        }
        public static bool VerifyCommitted(ServerBD db,ImpoundReceipt r)=>Proof(db,r,false);
        public static bool Reconcile(ServerBD db,ImpoundReceipt r)=>Proof(db,r,true);
    }
}
