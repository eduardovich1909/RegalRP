using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum MechanicServiceKind { Repair=1,Fuel=2 }
    public enum MechanicTargetKind { Native=0,Personal=1,Organization=2 }

    public sealed class MechanicServiceSnapshot
    {
        public MechanicServiceKind Kind;
        public MechanicTargetKind Target;
        public int Buyer,Seller,VehicleId,OrgId,OrgSlot,OrgRank,KeyNum,Price,UnitPrice,Liters,Cargo,TargetFuel,MaxFuel;
        public string BuyerLogin,SellerLogin,BuyerName,SellerName,Plate,Model,Owner;
        internal MechanicServiceSnapshot Copy()=>(MechanicServiceSnapshot)MemberwiseClone();
    }

    public sealed class MechanicServiceIntent
    {
        private readonly MechanicServiceSnapshot quote;
        private readonly object ba,bc,bs,sa,sc,ss,work,target,asset;
        private readonly long epoch;
        public Guid Token{get;}=Guid.NewGuid();public int Buyer=>quote.Buyer;public int Seller=>quote.Seller;
        public MechanicServiceKind Kind=>quote.Kind;public int Price=>quote.Price;public int Liters=>quote.Liters;public int UnitPrice=>quote.UnitPrice;
        public DateTime Expires{get;}
        internal MechanicServiceIntent(MechanicServiceSnapshot q,object ba,object bc,object bs,object sa,object sc,object ss,object work,object target,object asset,long epoch,DateTime now)
        {
            quote=q.Copy();this.ba=ba;this.bc=bc;this.bs=bs;this.sa=sa;this.sc=sc;this.ss=ss;this.work=work;this.target=target;this.asset=asset;this.epoch=epoch;Expires=now.AddMinutes(2);
        }
        internal bool Actor(object a,object c,object s)=>ReferenceEquals(ba,a)&&ReferenceEquals(bc,c)&&ReferenceEquals(bs,s);
        public bool Matches(MechanicServiceSnapshot q,object ba,object bc,object bs,object sa,object sc,object ss,object work,object target,object asset,long epoch,DateTime now)=>
            now<Expires&&Actor(ba,bc,bs)&&ReferenceEquals(this.sa,sa)&&ReferenceEquals(this.sc,sc)&&ReferenceEquals(this.ss,ss)&&
            ReferenceEquals(this.work,work)&&ReferenceEquals(this.target,target)&&ReferenceEquals(this.asset,asset)&&this.epoch==epoch&&
            MechanicServiceStore.Valid(q)&&MechanicServiceStore.Same(quote,q);
    }
    public sealed class MechanicServiceIntentStore
    {
        private readonly object Gate=new object();private readonly Dictionary<int,MechanicServiceIntent> pending=new Dictionary<int,MechanicServiceIntent>();
        public MechanicServiceIntent Issue(MechanicServiceSnapshot q,object ba,object bc,object bs,object sa,object sc,object ss,object work,object target,object asset,long epoch,DateTime now)
        {
            if(!MechanicServiceStore.Valid(q)||ba==null||bc==null||bs==null||sa==null||sc==null||ss==null||work==null||target==null||asset==null||
                ReferenceEquals(ba,sa)||ReferenceEquals(bc,sc)||ReferenceEquals(bs,ss)||ReferenceEquals(work,target))return null;
            lock(Gate)
            {
                foreach(var key in pending.Where(x=>now>=x.Value.Expires).Select(x=>x.Key).ToList())pending.Remove(key);
                if(pending.Values.Any(x=>x.Buyer==q.Buyer||x.Seller==q.Seller||x.Seller==q.Buyer||x.Buyer==q.Seller))return null;
                var token=new MechanicServiceIntent(q,ba,bc,bs,sa,sc,ss,work,target,asset,epoch,now);pending.Add(q.Buyer,token);return token;
            }
        }
        public MechanicServiceIntent Take(int buyer,Guid token,object a,object c,object s,DateTime now)
        {
            lock(Gate)
            {
                if(!pending.TryGetValue(buyer,out var i)||i.Token!=token||!i.Actor(a,c,s))return null;
                pending.Remove(buyer);return now<i.Expires?i:null;
            }
        }
    }
    [Table("mechanic_service_receipts")]
    public sealed class MechanicServiceReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("buyer")] public int Buyer{get;set;}
        [Column("seller")] public int Seller{get;set;}
        [Column("kind")] public int Kind{get;set;}
        [Column("target")] public int Target{get;set;}
        [Column("vehicle_id")] public int VehicleId{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("plate")] public string Plate{get;set;}
        [Column("model")] public string Model{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("liters")] public int Liters{get;set;}
        [Column("buyer_before")] public int BuyerBefore{get;set;}
        [Column("buyer_after")] public int BuyerAfter{get;set;}
        [Column("seller_before")] public int SellerBefore{get;set;}
        [Column("seller_after")] public int SellerAfter{get;set;}
        [Column("cargo_before")] public int CargoBefore{get;set;}
        [Column("cargo_after")] public int CargoAfter{get;set;}
        [Column("fuel_before")] public int FuelBefore{get;set;}
        [Column("fuel_after")] public int FuelAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class MechanicServiceStore
    {
        public static bool TryPrice(MechanicServiceKind kind,int repairPrice,int liters,int unit,int cargo,int fuel,int maxFuel,out int total)
        {
            total=0;
            if(kind==MechanicServiceKind.Repair){if(repairPrice<1000||repairPrice>1500||liters!=0||unit!=0)return false;total=repairPrice;return true;}
            if(kind!=MechanicServiceKind.Fuel||cargo<0||cargo>1000||liters<=0||liters>cargo||unit<1||unit>10||fuel<0||maxFuel<=0||fuel>maxFuel||liters>maxFuel-fuel)return false;
            long cost=(long)liters*unit;if(cost>int.MaxValue)return false;total=(int)cost;return true;
        }
        internal static bool Valid(MechanicServiceSnapshot q)=>q!=null&&q.Buyer>0&&q.Seller>0&&q.Buyer!=q.Seller&&
            !string.IsNullOrWhiteSpace(q.BuyerLogin)&&!string.IsNullOrWhiteSpace(q.SellerLogin)&&!string.Equals(q.BuyerLogin,q.SellerLogin,StringComparison.OrdinalIgnoreCase)&&
            !string.IsNullOrWhiteSpace(q.BuyerName)&&!string.IsNullOrWhiteSpace(q.SellerName)&&q.BuyerName!=q.SellerName&&
            !string.IsNullOrWhiteSpace(q.Plate)&&q.Plate.Length<=32&&!q.Plate.Any(char.IsControl)&&!string.IsNullOrWhiteSpace(q.Model)&&q.Model.Length<=64&&
            (q.Target==MechanicTargetKind.Personal?q.VehicleId>0&&q.OrgId==0&&q.KeyNum>=0&&!string.IsNullOrWhiteSpace(q.Owner)&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Organization?q.VehicleId==0&&q.OrgId>0&&q.OrgSlot>=0&&q.OrgSlot<15&&q.OrgRank>=0&&PurchaseStore.CanonicalPlate(q.Plate)!=null:
             q.Target==MechanicTargetKind.Native&&q.VehicleId==0&&q.OrgId==0)&&
            TryPrice(q.Kind,q.Price,q.Liters,q.UnitPrice,q.Cargo,q.TargetFuel,q.MaxFuel,out int amount)&&q.Price==amount;
        internal static bool Same(MechanicServiceSnapshot a,MechanicServiceSnapshot b)=>a.Kind==b.Kind&&a.Target==b.Target&&a.Buyer==b.Buyer&&a.Seller==b.Seller&&a.BuyerLogin==b.BuyerLogin&&a.SellerLogin==b.SellerLogin&&
            a.BuyerName==b.BuyerName&&a.SellerName==b.SellerName&&a.VehicleId==b.VehicleId&&a.OrgId==b.OrgId&&a.OrgSlot==b.OrgSlot&&a.OrgRank==b.OrgRank&&a.KeyNum==b.KeyNum&&
            a.Plate==b.Plate&&a.Model==b.Model&&a.Owner==b.Owner&&a.Price==b.Price&&a.UnitPrice==b.UnitPrice&&a.Liters==b.Liters&&a.Cargo==b.Cargo&&a.TargetFuel==b.TargetFuel&&a.MaxFuel==b.MaxFuel;
        public static MechanicServiceReceipt Settle(ServerBD db,MechanicServiceSnapshot q,Guid operation,int buyerCash,int sellerCash,Func<ServerBD,MechanicServiceReceipt,bool> capture=null)
        {
            if(!Valid(q)||operation==Guid.Empty||buyerCash<q.Price||sellerCash<0||(long)sellerCash+q.Price>int.MaxValue)return null;
            string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string buyerLogin=PurchaseStore.ExactAccount(db,q.BuyerLogin),sellerLogin=PurchaseStore.ExactAccount(db,q.SellerLogin);
            if(buyerLogin==null||sellerLogin==null||string.Equals(buyerLogin,sellerLogin,StringComparison.OrdinalIgnoreCase))return null;
            foreach(var pair in new[]{(buyerLogin,q.Buyer),(sellerLogin,q.Seller)}.OrderBy(x=>x.Item1,StringComparer.Ordinal))
            {
                var account=db.Accounts.Where(a=>a.Login==pair.Item1);
                if(account.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(account.Single(),pair.Item2))return null;
            }
            foreach(var pair in new[]{(q.Buyer,q.BuyerName,buyerCash),(q.Seller,q.SellerName,sellerCash)}.OrderBy(x=>x.Item1))
            {
                var chars=db.Characters.Where(c=>c.Uuid==pair.Item1&&!c.IsDelete);
                if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
                var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=pair.Item2||c.Money!=pair.Item3||(c.Demorgan??0)>0)return null;
            }
            // The durable receipt also records a pending native publication. An
            // interrupted process must not approve another service for either
            // captured actor while the prior payment remains unreconciled.
            if(db.GetTable<MechanicServiceReceipt>().Any(r=>r.Operation==token||!r.Published&&
                (r.Buyer==q.Buyer||r.Buyer==q.Seller||r.Seller==q.Buyer||r.Seller==q.Seller))||
                VehicleRepairStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleRepairStore.HasPending(db,q.Seller,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Seller,q.VehicleId,q.Plate)||
                GasCanStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||GasCanStore.HasPending(db,q.Seller,q.Target,q.VehicleId,q.OrgId,q.Plate)||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Buyer||r.Second==q.Buyer||r.First==q.Seller||r.Second==q.Seller)))return null;
            string normalized=q.Plate.Trim().ToUpperInvariant();
            int PersonalCount()=>db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            int OrgCount()=>db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",normalized));
            int nextCargo=q.Kind==MechanicServiceKind.Fuel?q.Cargo-q.Liters:0,nextFuel=q.Kind==MechanicServiceKind.Fuel?q.TargetFuel+q.Liters:0;
            if(q.Target==MechanicTargetKind.Personal)
            {
                var car=db.Vehicles.Where(v=>v.AutoId==q.VehicleId);
                if(car.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!AdminClearVehicleStore.Same(car.Single(),new AdminClearVehicleSnapshot{Id=q.VehicleId,Owner=q.Owner,Number=q.Plate,Model=q.Model,KeyNum=q.KeyNum})||
                    !PurchaseStore.AcquirePlateMutex(db,q.Plate)||PersonalCount()!=1||OrgCount()!=0||db.Auctions.Any(a=>a.Type==2&&a.ElementId==q.VehicleId&&!a.IsEnd))return null;
                if((q.Kind==MechanicServiceKind.Repair?car.Set(v=>v.Health,1000):car.Set(v=>v.Fuel,nextFuel)).Update()!=1)throw new InvalidOperationException("Mechanic personal vehicle changed.");
            }
            else if(q.Target==MechanicTargetKind.Organization)
            {
                var org=db.Organizations.Where(o=>o.Organization==q.OrgId);
                if(org.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1||org.Single().Status!=1)return null;
                if(!PurchaseStore.AcquirePlateMutex(db,q.Plate)||PersonalCount()!=0||OrgCount()!=1)return null;
                var cars=db.Orgvehicles.Where(v=>v.Organization==q.OrgId&&v.Number==q.Plate);
                if(cars.Set(v=>v.Model,v=>v.Model).Update()!=1)return null;
                var car=cars.Single();if(car.Model!=q.Model||car.Rank!=q.OrgRank||car.Position!=q.OrgSlot||db.Orgvehicles.Count(v=>v.Organization==q.OrgId&&v.Position==q.OrgSlot)!=1)return null;
                if(q.Kind==MechanicServiceKind.Fuel&&cars.Set(v=>v.Petrol,nextFuel).Update()!=1)throw new InvalidOperationException("Mechanic organization vehicle changed.");
            }
            else if((PurchaseStore.CanonicalPlate(q.Plate)!=null&&!PurchaseStore.AcquirePlateMutex(db,q.Plate))||PersonalCount()!=0||OrgCount()!=0)return null;
            // Repeat pending checks after exact asset/plate locks: another
            // occupant's gas can or station operation may have committed while waiting.
            if(db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",normalized))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",normalized))!=0||db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",normalized))!=0||VehicleRepairStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Buyer,q.VehicleId,q.Plate)||VehicleRepairStore.HasPending(db,q.Seller,q.VehicleId,q.Plate)||VehicleEvacStore.HasPending(db,q.Seller,q.VehicleId,q.Plate)||
                GasCanStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||GasCanStore.HasPending(db,q.Seller,q.Target,q.VehicleId,q.OrgId,q.Plate)||
                StationFuelStore.HasPending(db,q.Buyer,q.Target,q.VehicleId,q.OrgId,q.Plate)||StationFuelStore.HasPending(db,q.Seller,q.Target,q.VehicleId,q.OrgId,q.Plate)||
                GovernmentStationFuelStore.HasPending(db,q.Buyer,q.Plate)||GovernmentStationFuelStore.HasPending(db,q.Seller,q.Plate)||
                db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(q.VehicleId>0&&r.VehicleId==q.VehicleId||r.Plate.ToUpper().Trim()==normalized)))return null;
            if(!InventoryBatchStore.TransferWallets(db,q.Buyer,q.Seller,buyerCash,sellerCash,q.Price))return null;
            var r=new MechanicServiceReceipt{Operation=token,Buyer=q.Buyer,Seller=q.Seller,Kind=(int)q.Kind,Target=(int)q.Target,VehicleId=q.VehicleId,OrgId=q.OrgId,
                Plate=q.Plate,Model=q.Model,Price=q.Price,Liters=q.Liters,BuyerBefore=buyerCash,BuyerAfter=buyerCash-q.Price,SellerBefore=sellerCash,SellerAfter=sellerCash+q.Price,
                CargoBefore=q.Kind==MechanicServiceKind.Fuel?q.Cargo:0,CargoAfter=nextCargo,FuelBefore=q.Kind==MechanicServiceKind.Fuel?q.TargetFuel:0,FuelAfter=nextFuel,Published=false,Created=DateTime.UtcNow};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Mechanic receipt failed.");
            if(capture!=null&&!capture(db,r))throw new InvalidOperationException("Mechanic finance receipt failed.");
            tx.Commit();return r;
        }
        public static bool MarkPublished(ServerBD db,MechanicServiceReceipt r)=>r!=null&&!r.Published&&db.GetTable<MechanicServiceReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Buyer==r.Buyer&&x.Seller==r.Seller&&x.Kind==r.Kind&&x.Target==r.Target&&x.VehicleId==r.VehicleId&&x.OrgId==r.OrgId&&
                x.Plate==r.Plate&&x.Model==r.Model&&x.Price==r.Price&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
