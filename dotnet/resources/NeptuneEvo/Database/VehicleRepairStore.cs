using System;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class VehicleRepairSnapshot
    {
        public int Actor,Price,CacheHealth,NativeHealth,Fuel,Capacity,GarageId,GarageBaseType,GarageUpgrade;
        public string Login,Name,HouseId,HouseOwner,Roommates,GarageSlots;
        public bool Air;
        public AdminClearVehicleSnapshot Vehicle;
    }
    [Table("vehicle_repair_receipts")]
    public sealed class VehicleRepairReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("owner")] public string Owner{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("native_health_before")] public int NativeHealthBefore{get;set;}
        [Column("cache_health_before")] public int CacheHealthBefore{get;set;}
        [Column("db_health_before")] public int DbHealthBefore{get;set;}
        [Column("health_after")] public int HealthAfter{get;set;}
        [Column("fuel")] public int Fuel{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class VehicleRepairResult
    {
        public VehicleRepairReceipt Receipt;
    }
    public static class VehicleRepairStore
    {
        public static bool NeedsRepair(int native,int cache)=>native<=0||cache<=0;
        private static bool Access(VehicleRepairSnapshot q)
        {
            if(q.Air)return q.Vehicle.Owner==q.Name&&q.GarageId==0;
            if(!int.TryParse(q.HouseId,out int houseId)||houseId<0||houseId.ToString()!=q.HouseId||string.IsNullOrWhiteSpace(q.HouseOwner)||q.GarageId<0||
                !OrgVehicleGovSaleStore.JsonEqual(q.Roommates,q.Roommates))return false;
            try
            {
                using var d=JsonDocument.Parse(q.Roommates);
                if(d.RootElement.ValueKind!=JsonValueKind.Object)return false;
                var residents=d.RootElement.EnumerateObject().ToArray();
                if(residents.Any(x=>string.IsNullOrWhiteSpace(x.Name)||x.Value.ValueKind!=JsonValueKind.Object)||
                    residents.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=residents.Length)return false;
                bool Member(string n)=>q.HouseOwner==n||residents.Any(x=>x.Name==n);
                if(!Member(q.Name)||!Member(q.Vehicle.Owner))return false;
                var slots=AdminClearVehicleStore.ParseSlots(q.GarageSlots);
                int type=q.GarageUpgrade==-1?q.GarageBaseType:q.GarageUpgrade;
                if(slots==null||slots.Values.Count(v=>v==q.Vehicle.Id)>1||HouseSaleStore.Capacity(type)<=0)return false;
                bool assigned=slots.Any(p=>p.Value==q.Vehicle.Id&&p.Key>=0&&p.Key<HouseSaleStore.Capacity(type));
                // The phone exposes another resident's car only with a slot.
                // Own parking vehicle can be unassigned in a one-space outdoor garage.
                return assigned||q.Vehicle.Owner==q.Name&&(type==-1||type==6);
            }
            catch(JsonException){return false;}
        }
        private static bool ValidCommon(VehicleRepairSnapshot q,bool stored=false)=>q!=null&&q.Actor>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&q.Price>0&&
            q.Vehicle!=null&&q.Vehicle.Id>0&&q.Vehicle.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.Vehicle.Owner)&&!string.IsNullOrWhiteSpace(q.Vehicle.Model)&&
            PurchaseStore.CanonicalPlate(q.Vehicle.Number)!=null&&q.Capacity>0&&q.Capacity<=500&&q.Fuel>=0&&q.Fuel<=q.Capacity&&
            q.CacheHealth>=0&&q.CacheHealth<=1000&&(stored?q.NativeHealth==-1:q.NativeHealth>=0&&q.NativeHealth<=1000);
        internal static bool ValidAsset(VehicleRepairSnapshot q)=>ValidCommon(q)&&Access(q);
        private static bool PublicOwnerScope(VehicleRepairSnapshot q)=>!q.Air&&q.Vehicle.Owner==q.Name&&q.GarageId==0&&
            q.GarageBaseType==0&&q.GarageUpgrade==0&&q.HouseId==null&&q.HouseOwner==null&&q.Roommates==null&&q.GarageSlots==null;
        internal static bool ValidPublicAsset(VehicleRepairSnapshot q)=>ValidCommon(q)&&PublicOwnerScope(q);
        internal static bool ValidStoredPublicAsset(VehicleRepairSnapshot q)=>ValidCommon(q,true)&&PublicOwnerScope(q)&&
            PublicStoredVehicleModels.TryGetClass(q.Vehicle.Model,out int cls)&&cls>=0&&cls<=9;
        public static bool Valid(VehicleRepairSnapshot q)=>ValidAsset(q)&&NeedsRepair(q.NativeHealth,q.CacheHealth);
        public static bool HasPending(ServerBD db,int actor,int vehicleId,string plate)
        {
            if(db==null||string.IsNullOrWhiteSpace(plate))return true;
            string canonical=plate.Trim().ToUpperInvariant();
            return db.GetTable<VehicleRepairReceipt>().Any(r=>!r.Published&&(r.Actor==actor||vehicleId>0&&r.VehicleId==vehicleId||r.Plate.ToUpper().Trim()==canonical));
        }
        // Caller owns a transaction. Both recovery operations share exactly
        // the same persisted actor, house, garage and asset authority.
        internal static bool LockScope(ServerBD db,VehicleRepairSnapshot q,int cash,out IQueryable<Characters> chars,out IQueryable<Vehicles> cars,out Vehicles car,bool publicParking=false,bool storedPublicParking=false)
        {
            chars=null;cars=null;car=null;
            if(storedPublicParking&&!publicParking||publicParking&&!(storedPublicParking?ValidStoredPublicAsset(q):ValidPublicAsset(q)))return false;
            string plate=PurchaseStore.CanonicalPlate(q.Vehicle.Number);
            string login=PurchaseStore.ExactAccount(db,q.Login);
            if(login==null)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);
            if(accounts.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!CompensationStore.Owns(accounts.Single(),q.Actor))return false;
            chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete&&c.Money==cash);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var c=chars.Single();
            if(c.Firstname+"_"+c.Lastname!=q.Name||(c.Demorgan??0)>0||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Actor||r.Second==q.Actor)))return false;
            if(!q.Air&&!publicParking)
            {
                var houses=db.Houses.Where(h=>h.Id==q.HouseId);
                if(houses.Set(h=>h.Owner,h=>h.Owner).Update()!=1)return false;
                var h=houses.Single();
                if(h.Owner!=q.HouseOwner||h.Garage!=q.GarageId||!OrgVehicleGovSaleStore.JsonEqual(h.Roommates,q.Roommates)||
                    db.Houses.Count(x=>x.Garage==q.GarageId)!=1||db.Auctions.Any(a=>a.Type==0&&a.ElementId==int.Parse(q.HouseId)&&!a.IsEnd))return false;
                var garages=db.Garages.Where(g=>g.Id==q.GarageId);
                if(garages.Set(g=>g.CarSlots,g=>g.CarSlots).Update()!=1)return false;
                var g=garages.Single();
                if(g.Type!=q.GarageBaseType||g.Upgraded!=q.GarageUpgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.GarageSlots))return false;
            }
            if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PurchaseStore.CountPlateVehicles(db,plate)!=1||
                db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||
                HasPending(db,q.Actor,q.Vehicle.Id,plate)||db.Execute<int>("SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND (actor=@actor OR garage_id=@garage)",new DataParameter("actor",q.Actor),new DataParameter("garage",q.GarageId))!=0||VehicleEvacStore.HasPending(db,q.Actor,q.Vehicle.Id,plate)||
                StationFuelStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,q.Vehicle.Id,0,plate)||GovernmentStationFuelStore.HasPending(db,q.Actor,plate)||
                GasCanStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,q.Vehicle.Id,0,plate)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Actor||r.Seller==q.Actor||r.VehicleId==q.Vehicle.Id||r.Plate.ToUpper().Trim()==plate)))return false;
            cars=db.Vehicles.Where(v=>v.AutoId==q.Vehicle.Id);
            if(cars.Set(v=>v.Holder,v=>v.Holder).Update()!=1)return false;
            car=cars.Single();
            if(!AdminClearVehicleStore.Same(car,q.Vehicle)||car.Health<0||car.Health>1000||car.Fuel<0||car.Fuel>q.Capacity||
                db.Auctions.Any(a=>a.Type==2&&a.ElementId==q.Vehicle.Id&&!a.IsEnd)||
                db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==q.Vehicle.Id&&t.IsEvac&&!t.Toggled))return false;
            return true;
        }
        public static VehicleRepairResult Repair(ServerBD db,VehicleRepairSnapshot q,Guid operation,int cash,DateTime now)
        {
            if(db==null||!Valid(q)||operation==Guid.Empty||cash<q.Price)return null;
            string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockScope(db,q,cash,out var chars,out var cars,out var car)||db.GetTable<VehicleRepairReceipt>().Any(r=>r.Operation==token))return null;
            if(cars.Set(v=>v.Health,1000).Set(v=>v.Fuel,q.Fuel).Update()!=1||chars.Set(x=>x.Money,cash-q.Price).Update()!=1)
                throw new InvalidOperationException("Vehicle repair settlement changed.");
            var receipt=new VehicleRepairReceipt{Operation=token,Actor=q.Actor,VehicleId=q.Vehicle.Id,Owner=q.Vehicle.Owner,Plate=q.Vehicle.Number,Model=q.Vehicle.Model,
                Price=q.Price,CashBefore=cash,CashAfter=cash-q.Price,NativeHealthBefore=q.NativeHealth,CacheHealthBefore=q.CacheHealth,DbHealthBefore=car.Health,
                HealthAfter=1000,Fuel=q.Fuel,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Vehicle repair receipt failed.");
            tx.Commit();return new VehicleRepairResult{Receipt=receipt};
        }
        public static bool MarkPublished(ServerBD db,VehicleRepairReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<VehicleRepairReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.VehicleId==r.VehicleId&&x.Owner==r.Owner&&x.Plate==r.Plate&&x.Model==r.Model&&x.Price==r.Price&&
                x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.NativeHealthBefore==r.NativeHealthBefore&&x.CacheHealthBefore==r.CacheHealthBefore&&
                x.DbHealthBefore==r.DbHealthBefore&&x.HealthAfter==r.HealthAfter&&x.Fuel==r.Fuel&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
