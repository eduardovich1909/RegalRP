using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class StationFuelSnapshot
    {
        public int Buyer,BizId,BizBankId,UnitPrice,Stock,VehicleId,OrgId,OrgSlot,OrgRank,KeyNum,Fuel,MaxFuel;
        public MechanicTargetKind Target;
        public string BuyerLogin,BuyerName,Owner,Plate,Model,VehicleOwner;
    }
    [Table("station_fuel_receipts")]
    public sealed class StationFuelReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("biz_id")] public int BizId{get;set;}
        [Column("target")] public int Target{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("liters")] public int Liters{get;set;}
        [Column("fuel_before")] public int FuelBefore{get;set;}
        [Column("fuel_after")] public int FuelAfter{get;set;}
        [Column("persisted_fuel_before")] public int PersistedFuelBefore{get;set;}
        [Column("buyer_before")] public int BuyerBefore{get;set;}
        [Column("buyer_after")] public int BuyerAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class StationFuelResult:ShopSaleResult
    {
        public StationFuelReceipt Receipt;
    }
    public static class StationFuelStore
    {
        public static bool TryQuote(int fuel,int maxFuel,int requested,int unit,out int liters,out int total)
        {
            liters=total=0;
            if(maxFuel<=0||maxFuel>500||fuel<0||fuel>=maxFuel||unit<=0||requested<=0)return false;
            int quantity=requested==9999?maxFuel-fuel:requested;
            if(quantity>maxFuel-fuel||(long)quantity*unit>int.MaxValue)return false;
            liters=quantity;total=quantity*unit;return true;
        }
        public static bool Valid(StationFuelSnapshot q)=>q!=null&&q.Buyer>0&&q.BizId>=0&&q.BizBankId>0&&q.Stock>0&&
            !string.IsNullOrWhiteSpace(q.BuyerLogin)&&!string.IsNullOrWhiteSpace(q.BuyerName)&&!string.IsNullOrWhiteSpace(q.Owner)&&
            !string.IsNullOrWhiteSpace(q.Plate)&&q.Plate.Length<=32&&!q.Plate.Any(char.IsControl)&&
            !string.IsNullOrWhiteSpace(q.Model)&&q.Model.Length<=64&&
            TryQuote(q.Fuel,q.MaxFuel,1,q.UnitPrice,out _,out _)&&
            (q.Target==MechanicTargetKind.Personal?q.VehicleId>0&&q.OrgId==0&&q.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.VehicleOwner)&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Organization?q.VehicleId==0&&q.OrgId>0&&q.OrgSlot>=0&&q.OrgSlot<15&&q.OrgRank>=0&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Native&&q.VehicleId==0&&q.OrgId==0);
        public static bool Same(StationFuelSnapshot a,StationFuelSnapshot b)=>a!=null&&b!=null&&
            a.Buyer==b.Buyer&&a.BuyerLogin==b.BuyerLogin&&a.BuyerName==b.BuyerName&&a.BizId==b.BizId&&a.BizBankId==b.BizBankId&&a.Owner==b.Owner&&
            a.UnitPrice==b.UnitPrice&&a.Stock==b.Stock&&a.Target==b.Target&&a.VehicleId==b.VehicleId&&a.OrgId==b.OrgId&&a.OrgSlot==b.OrgSlot&&a.OrgRank==b.OrgRank&&
            a.KeyNum==b.KeyNum&&a.Plate==b.Plate&&a.Model==b.Model&&a.VehicleOwner==b.VehicleOwner&&a.Fuel==b.Fuel&&a.MaxFuel==b.MaxFuel;

        // Pending native publication is conservative across actor or exact asset.
        // Plate comparison also catches a renamed/reclassified alias until reconciled.
        public static bool HasPending(ServerBD db,int buyer,MechanicTargetKind target,int vehicleId,int orgId,string plate)
        {
            if(db==null||string.IsNullOrWhiteSpace(plate))return true;
            string normalized=plate.Trim().ToUpperInvariant();
            return db.GetTable<StationFuelReceipt>().Any(r=>!r.Published&&
                (r.Buyer==buyer||(vehicleId>0&&r.VehicleId==vehicleId)||
                 (orgId>0&&r.OrgId==orgId&&r.Plate.ToUpper().Trim()==normalized)||r.Plate.ToUpper().Trim()==normalized));
        }
        public static StationFuelResult Buy(ServerBD db,StationFuelSnapshot q,Guid operation,int cash,string products,int profitBankId,int profitBalance,int requested,DateTime now,Func<ServerBD,int,int,int,int,bool> capture=null)
        {
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryQuote(q.Fuel,q.MaxFuel,requested,q.UnitPrice,out int liters,out int total)||q.Stock<liters||cash<total)return null;
            string token=operation.ToString("N"),normalized=q.Plate.Trim().ToUpperInvariant();
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Shared shop preparation locks the exact account, character, business
            // and private profit-bank rows. No stock or money changes yet.
            var sale=BusinessShopStore.PrepareFuel(db,q.BuyerLogin,q.Buyer,cash,q.BizId,q.Owner,q.BizBankId,products,q.UnitPrice,q.Stock,profitBankId,profitBalance,liters,total);
            if(sale==null)return null;
            var buyer=db.Characters.Single(c=>c.Uuid==q.Buyer);
            if(buyer.Firstname+"_"+buyer.Lastname!=q.BuyerName||(buyer.Demorgan??0)>0||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Buyer||r.Second==q.Buyer)))return null;
            // All persistent plate aliases share this mutex. Native entities may
            // have a legacy plate format, but must not shadow any persisted asset.
            if(PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))return null;
            int personalCount=db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            int orgCount=db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            if(db.GetTable<StationFuelReceipt>().Any(r=>r.Operation==token)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new DataParameter("plate",q.Plate.Trim().ToUpperInvariant()))!=0||HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||GovernmentStationFuelStore.HasPending(db,q.Buyer,q.Plate)||GasCanStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||VehicleRepairStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==q.Buyer||r.Seller==q.Buyer||
                    (q.VehicleId>0&&r.VehicleId==q.VehicleId)||r.Plate.ToUpper().Trim()==normalized)))return null;
            int fuelAfter=q.Fuel+liters,persistedBefore=-1;
            if(q.Target==MechanicTargetKind.Personal)
            {
                if(personalCount!=1||orgCount!=0||db.Auctions.Any(a=>a.Type==2&&a.ElementId==q.VehicleId&&!a.IsEnd))return null;
                var rows=db.Vehicles.Where(v=>v.AutoId==q.VehicleId);
                if(rows.Set(v=>v.Holder,v=>v.Holder).Update()!=1)return null;
                var row=rows.Single();
                if(!AdminClearVehicleStore.Same(row,new AdminClearVehicleSnapshot{Id=q.VehicleId,Owner=q.VehicleOwner,Number=q.Plate,Model=q.Model,KeyNum=q.KeyNum})||
                    row.Health<=0||row.Fuel<0||row.Fuel>q.MaxFuel)return null;
                // Native fuel may have changed since the last periodic save.
                // Preserve the actual older value in the durable audit receipt.
                persistedBefore=row.Fuel;
                if(rows.Set(v=>v.Fuel,fuelAfter).Update()!=1)throw new InvalidOperationException("Station personal fuel changed.");
            }
            else if(q.Target==MechanicTargetKind.Organization)
            {
                if(personalCount!=0||orgCount!=1)return null;
                var org=db.Organizations.Where(o=>o.Organization==q.OrgId);
                if(org.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1||org.Single().Status!=1)return null;
                var rows=db.Orgvehicles.Where(v=>v.Organization==q.OrgId&&v.Number==q.Plate);
                if(rows.Set(v=>v.Model,v=>v.Model).Update()!=1)return null;
                var row=rows.Single();
                if(!string.Equals(row.Number,q.Plate,StringComparison.Ordinal)||row.Model!=q.Model||row.Rank!=q.OrgRank||row.Position!=q.OrgSlot||
                    row.Petrol<0||row.Petrol>q.MaxFuel||db.Orgvehicles.Count(v=>v.Organization==q.OrgId&&v.Position==q.OrgSlot)!=1)return null;
                persistedBefore=row.Petrol;
                if(rows.Set(v=>v.Petrol,fuelAfter).Update()!=1)throw new InvalidOperationException("Station organization fuel changed.");
            }
            else if(personalCount!=0||orgCount!=0)return null;
            sale.Complete(now,capture);
            var receipt=new StationFuelReceipt{Operation=token,Buyer=q.Buyer,BizId=q.BizId,Target=(int)q.Target,VehicleId=q.VehicleId,OrgId=q.OrgId,
                Plate=q.Plate,Model=q.Model,Price=total,Liters=liters,FuelBefore=q.Fuel,FuelAfter=fuelAfter,PersistedFuelBefore=persistedBefore,
                BuyerBefore=cash,BuyerAfter=sale.Cash,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Station fuel receipt failed.");
            tx.Commit();
            return new StationFuelResult{Cash=sale.Cash,Bank=sale.Bank,Stock=sale.Stock,Price=sale.Price,Products=sale.Products,Receipt=receipt};
        }
        public static bool MarkPublished(ServerBD db,StationFuelReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<StationFuelReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Buyer==r.Buyer&&x.BizId==r.BizId&&x.Target==r.Target&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&
                x.Plate==r.Plate&&x.Model==r.Model&&x.Price==r.Price&&x.Liters==r.Liters&&x.FuelBefore==r.FuelBefore&&x.FuelAfter==r.FuelAfter&&
                x.PersistedFuelBefore==r.PersistedFuelBefore&&x.BuyerBefore==r.BuyerBefore&&x.BuyerAfter==r.BuyerAfter&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
