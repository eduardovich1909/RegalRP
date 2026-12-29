using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Concurrent;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum VehicleEvacDestination { Air=1,Interior=2,Parking=3 }
    public sealed class VehicleEvacSnapshot
    {
        public VehicleRepairSnapshot Asset;
        public VehicleEvacDestination Destination;
        public int Dimension,Slot=-1;
        public float X,Y,Z,Heading;
        public float SourceX,SourceY,SourceZ;
        public int SourceDimension;
    }
    [Table("vehicle_evac_receipts")]
    public sealed class VehicleEvacReceipt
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
        [Column("destination")] public int Destination{get;set;}
        [Column("garage_id")] public int GarageId{get;set;}
        [Column("slot")] public int Slot{get;set;}
        [Column("dimension")] public int Dimension{get;set;}
        [Column("source_position")] public string SourcePosition{get;set;}
        [Column("destination_position")] public string DestinationPosition{get;set;}
        [Column("destination_rotation")] public string DestinationRotation{get;set;}
        [Column("position_after")] public string PositionAfter{get;set;}
        [Column("rotation_after")] public string RotationAfter{get;set;}
        [Column("health_before")] public int HealthBefore{get;set;}
        [Column("native_health_before")] public int NativeHealthBefore{get;set;}
        [Column("db_health_before")] public int DbHealthBefore{get;set;}
        [Column("db_fuel_before")] public int DbFuelBefore{get;set;}
        [Column("db_position_before")] public string DbPositionBefore{get;set;}
        [Column("db_rotation_before")] public string DbRotationBefore{get;set;}
        [Column("health_after")] public int HealthAfter{get;set;}
        [Column("fuel")] public int Fuel{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class VehicleEvacResult { public VehicleEvacReceipt Receipt; }
    public static class VehicleEvacStore
    {
        private static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n)&&Math.Abs(n)<=1000000f;
        internal static string Vector(float x,float y,float z)=>JsonSerializer.Serialize(new{x,y,z});
        public static bool AlreadyAt(float sx,float sy,float sz,int sd,float x,float y,float z,int d)=>
            sd==d&&Math.Pow((double)sx-x,2)+Math.Pow((double)sy-y,2)+Math.Pow((double)sz-z,2)<=2.25;
        public static bool Valid(VehicleEvacSnapshot s)
        {
            var q=s?.Asset;
            if(!VehicleRepairStore.ValidAsset(q)||s.SourceDimension!=0||s.Dimension<0||!Finite(s.X)||!Finite(s.Y)||!Finite(s.Z)||!Finite(s.Heading)||
                !Finite(s.SourceX)||!Finite(s.SourceY)||!Finite(s.SourceZ)||AlreadyAt(s.SourceX,s.SourceY,s.SourceZ,s.SourceDimension,s.X,s.Y,s.Z,s.Dimension))return false;
            if(s.Destination==VehicleEvacDestination.Air)return q.Air&&s.Dimension==0&&s.Slot==-1;
            // A destroyed ground car must be restored first; the old interior
            // helper silently refused it while the caller still charged.
            if(q.Air||VehicleRepairStore.NeedsRepair(q.NativeHealth,q.CacheHealth))return false;
            int type=q.GarageUpgrade==-1?q.GarageBaseType:q.GarageUpgrade;
            if(s.Destination==VehicleEvacDestination.Parking)return (type==-1||type==6)&&s.Dimension==0&&s.Slot==-1;
            var slots=AdminClearVehicleStore.ParseSlots(q.GarageSlots);
            return s.Destination==VehicleEvacDestination.Interior&&type!=-1&&type!=6&&s.Dimension>0&&
                s.Slot>=0&&s.Slot<HouseSaleStore.Capacity(type)&&slots!=null&&slots.TryGetValue(s.Slot,out int id)&&id==q.Vehicle.Id;
        }
        // Pure exact registry transition; caller serializes vehicle operations.
        public static bool TryMoveRegistry<T>(ConcurrentDictionary<string,T> personal,ConcurrentDictionary<string,T> garage,string plate,T handle,bool toPersonal) where T:class
        {
            if(personal==null||garage==null||ReferenceEquals(personal,garage)||string.IsNullOrWhiteSpace(plate)||handle==null)return false;
            bool p=personal.TryGetValue(plate,out var a),g=garage.TryGetValue(plate,out var b);
            if(p==g||p&&!ReferenceEquals(a,handle)||g&&!ReferenceEquals(b,handle))return false;
            var current=p?personal:garage;var desired=toPersonal?personal:garage;
            if(!ReferenceEquals(current,desired))
            {
                if(!((ICollection<KeyValuePair<string,T>>)current).Remove(new KeyValuePair<string,T>(plate,handle)))return false;
                if(!desired.TryAdd(plate,handle)){current.TryAdd(plate,handle);return false;}
            }
            return desired.TryGetValue(plate,out var observed)&&ReferenceEquals(observed,handle)&&!(toPersonal?garage:personal).ContainsKey(plate);
        }
        private static bool ReadVector(string raw,out float x,out float y,out float z)
        {
            x=y=z=0;
            if(!OrgVehicleGovSaleStore.JsonEqual(raw,raw))return false;
            try
            {
                using var d=JsonDocument.Parse(raw);
                return d.RootElement.TryGetProperty("x",out var a)&&a.TryGetSingle(out x)&&Finite(x)&&
                    d.RootElement.TryGetProperty("y",out var b)&&b.TryGetSingle(out y)&&Finite(y)&&
                    d.RootElement.TryGetProperty("z",out var c)&&c.TryGetSingle(out z)&&Finite(z);
            }
            catch(JsonException){return false;}catch(InvalidOperationException){return false;}
        }
        public static bool HasPending(ServerBD db,int actor,int vehicleId,string plate)
        {
            if(db==null||string.IsNullOrWhiteSpace(plate))return true;
            string normalized=plate.Trim().ToUpperInvariant();
            return db.GetTable<VehicleEvacReceipt>().Any(r=>!r.Published&&(r.Actor==actor||vehicleId>0&&r.VehicleId==vehicleId||r.Plate.ToUpper().Trim()==normalized));
        }
        public static VehicleEvacResult Settle(ServerBD db,VehicleEvacSnapshot s,Guid operation,int cash,DateTime now)
        {
            if(db==null||!Valid(s)||operation==Guid.Empty||cash<s.Asset.Price)return null;
            var q=s.Asset;string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!VehicleRepairStore.LockScope(db,q,cash,out var chars,out var cars,out var car)||
                db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==token))return null;
            if(s.Destination==VehicleEvacDestination.Parking)
            {
                var g=db.Garages.Single(r=>r.Id==q.GarageId);
                if(!ReadVector(g.Position,out float x,out float y,out float z)||!ReadVector(g.Rotation,out _,out _,out float heading)||
                    Math.Abs(s.X-x)>.05||Math.Abs(s.Y-y)>.05||Math.Abs(s.Z-(z+.3f))>.05||Math.Abs(s.Heading-heading)>.05)return null;
            }
            string dest=Vector(s.X,s.Y,s.Z),rotation=Vector(0,0,s.Heading);
            string savedPosition=s.Destination==VehicleEvacDestination.Interior?"":dest,savedRotation=s.Destination==VehicleEvacDestination.Interior?"":rotation;
            if(cars.Set(v=>v.Health,1000).Set(v=>v.Fuel,q.Fuel).Set(v=>v.Position,savedPosition).Set(v=>v.Rotation,savedRotation).Update()!=1||
                chars.Set(c=>c.Money,cash-q.Price).Update()!=1)throw new InvalidOperationException("Vehicle evacuation settlement changed.");
            var receipt=new VehicleEvacReceipt{Operation=token,Actor=q.Actor,VehicleId=q.Vehicle.Id,Owner=q.Vehicle.Owner,Plate=q.Vehicle.Number,Model=q.Vehicle.Model,
                Price=q.Price,CashBefore=cash,CashAfter=cash-q.Price,Destination=(int)s.Destination,GarageId=q.GarageId,Slot=s.Slot,Dimension=s.Dimension,
                SourcePosition=Vector(s.SourceX,s.SourceY,s.SourceZ),DestinationPosition=dest,DestinationRotation=rotation,PositionAfter=savedPosition,RotationAfter=savedRotation,
                HealthBefore=q.CacheHealth,NativeHealthBefore=q.NativeHealth,DbHealthBefore=car.Health,DbFuelBefore=car.Fuel,DbPositionBefore=car.Position??"",DbRotationBefore=car.Rotation??"",HealthAfter=1000,Fuel=q.Fuel,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Vehicle evacuation receipt failed.");
            tx.Commit();return new VehicleEvacResult{Receipt=receipt};
        }
        public static bool MarkPublished(ServerBD db,VehicleEvacReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<VehicleEvacReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.VehicleId==r.VehicleId&&x.Plate==r.Plate&&x.Owner==r.Owner&&x.Model==r.Model&&
                x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.Destination==r.Destination&&x.GarageId==r.GarageId&&x.Slot==r.Slot&&x.Dimension==r.Dimension&&
                x.SourcePosition==r.SourcePosition&&x.DestinationPosition==r.DestinationPosition&&x.DestinationRotation==r.DestinationRotation&&x.PositionAfter==r.PositionAfter&&x.RotationAfter==r.RotationAfter&&
                x.HealthBefore==r.HealthBefore&&x.NativeHealthBefore==r.NativeHealthBefore&&x.DbHealthBefore==r.DbHealthBefore&&x.DbFuelBefore==r.DbFuelBefore&&
                x.DbPositionBefore==r.DbPositionBefore&&x.DbRotationBefore==r.DbRotationBefore&&x.HealthAfter==r.HealthAfter&&x.Fuel==r.Fuel&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
