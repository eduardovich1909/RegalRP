using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Collections.Concurrent;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public enum VehicleEvacDestination { Air=1,Interior=2,Parking=3,PublicParking=4,PublicStoredParking=5 }
    // Server-authored native class observations are persisted separately from
    // the packaged metadata so installed DLC can be retrieved after a restart.
    // Never overwrite conflicting observations or the trusted stock catalogue.
    public sealed class VehicleObservedClassCache
    {
        private readonly object Gate=new object();
        private readonly string FilePath;
        private readonly Dictionary<uint,int> Entries=new Dictionary<uint,int>();
        private bool Healthy=true;
        public VehicleObservedClassCache(string filePath)
        {
            FilePath=Path.GetFullPath(filePath);
            try
            {
                if(!File.Exists(FilePath))return;
                using var doc=JsonDocument.Parse(File.ReadAllText(FilePath));
                foreach(var entry in doc.RootElement.EnumerateObject())
                {
                    if(!uint.TryParse(entry.Name,out uint hash)||!entry.Value.TryGetInt32(out int cls)||cls<0||cls>9||Entries.ContainsKey(hash))
                        throw new InvalidDataException("Invalid observed vehicle class.");
                    Entries.Add(hash,cls);
                }
            }
            catch{Entries.Clear();Healthy=false;}
        }
        public bool TryGet(uint hash,out int cls)
        {lock(Gate){cls=-1;return Healthy&&Entries.TryGetValue(hash,out cls);}}
        public bool TryRecord(uint hash,int cls)
        {
            if(hash==0||cls<0||cls>9)return false;
            lock(Gate)
            {
                if(!Healthy)return false;
                if(Entries.TryGetValue(hash,out int existing))return existing==cls;
                var next=new Dictionary<uint,int>(Entries){{hash,cls}};
                string temporary=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        var data=System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(next.ToDictionary(x=>x.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),x=>x.Value)));
                        file.Write(data,0,data.Length);file.Flush(true);
                    }
                    File.Move(temporary,FilePath,true);
                    Entries.Add(hash,cls);return true;
                }
                catch{return false;}
                finally{try{if(File.Exists(temporary))File.Delete(temporary);}catch{}}
            }
        }
    }
    // Trusted packaged GTA model metadata plus exact native observations,
    // never a class or model hash supplied by a remote client.
    public static class PublicStoredVehicleModels
    {
        private static readonly Lazy<Dictionary<uint,int>> Classes=new Lazy<Dictionary<uint,int>>(()=>{
            var result=new Dictionary<uint,int>();
            try
            {
                using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine("dotnet","vehicleData.json")));
                foreach(var entry in doc.RootElement.EnumerateObject())
                    if(uint.TryParse(entry.Name,out uint hash)&&entry.Value.TryGetProperty("VehicleClass",out var value)&&value.TryGetInt32(out int cls)&&cls>=0&&cls<=22)
                        result.Add(hash,cls);
            }
            catch{result.Clear();}
            return result;
        });
        private static readonly Lazy<VehicleObservedClassCache> Observed=new Lazy<VehicleObservedClassCache>(()=>
            new VehicleObservedClassCache(Path.Combine("settings","public-parking-observed-models.json")));
        private static bool TryHash(string model,out uint hash)
        {
            hash=0;
            if(string.IsNullOrEmpty(model)||model.Length>64||model.Any(c=>!(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='_')))return false;
            unchecked
            {
                foreach(char c in model.ToLowerInvariant()){hash+=(byte)c;hash+=hash<<10;hash^=hash>>6;}
                hash+=hash<<3;hash^=hash>>11;hash+=hash<<15;
            }
            return hash!=0;
        }
        public static bool TryGetClass(string model,out int cls)
        {
            cls=-1;
            return TryHash(model,out uint hash)&&(Classes.Value.TryGetValue(hash,out cls)||Observed.Value.TryGet(hash,out cls));
        }
        public static bool TryRecordNativeClass(string model,uint nativeHash,int cls)
        {
            if(cls<0||cls>9||!TryHash(model,out uint expected)||expected!=nativeHash)return false;
            return Classes.Value.TryGetValue(expected,out int stock)?stock==cls:Observed.Value.TryRecord(expected,cls);
        }
    }
    public sealed class VehicleEvacSnapshot
    {
        public VehicleRepairSnapshot Asset;
        public VehicleEvacDestination Destination;
        public int Dimension,Slot=-1,PublicSite,PublicPad;
        public float X,Y,Z,Heading;
        public float SourceX,SourceY,SourceZ;
        public int SourceDimension;
    }
    // Trusted server configuration, never parsed from a remote event. Disabled
    // configurations cannot expose an interaction or authorize settlement.
    public sealed class PublicParkingLayout
    {
        public sealed class Point
        {
            public float X{get;} public float Y{get;} public float Z{get;} public float Heading{get;}
            internal Point(float x,float y,float z,float heading){X=x;Y=y;Z=z;Heading=heading;}
            public double Distance(float x,float y,float z)=>Math.Sqrt(Math.Pow((double)X-x,2)+Math.Pow((double)Y-y,2)+Math.Pow((double)Z-z,2));
            public bool ContainsInteraction(float x,float y,float z)=>Math.Pow((double)X-x,2)+Math.Pow((double)Y-y,2)<=4&&Math.Abs((double)Z-z)<=1.5;
        }
        public sealed class Pad
        {
            public int Id{get;} public Point Position{get;}
            internal Pad(int id,Point position){Id=id;Position=position;}
        }
        public sealed class Site
        {
            public int Id{get;} public string Name{get;} public Point Booth{get;} public float MaxPadDistance{get;} public int? Fee{get;} public IReadOnlyList<Pad> Pads{get;}
            internal Site(int id,string name,Point booth,float maxPadDistance,int? fee,IEnumerable<Pad> pads){Id=id;Name=name;Booth=booth;MaxPadDistance=maxPadDistance;Fee=fee;Pads=Array.AsReadOnly(pads.ToArray());}
        }
        public bool Enabled{get;} private bool UseEvacuationFee{get;} public IReadOnlyList<Site> Sites{get;}
        private PublicParkingLayout(bool enabled,bool useEvacuationFee,IEnumerable<Site> sites){Enabled=enabled;UseEvacuationFee=useEvacuationFee;Sites=Array.AsReadOnly(sites.ToArray());}
        public Site Find(int id)=>Enabled?Sites.SingleOrDefault(x=>x.Id==id):null;
        // The fixed trusted site tariff takes precedence. The legacy fallback is
        // used only for configurations that explicitly opt into global evacuation.
        public int FeeFor(int siteId,int legacyEvacuationFee)
        {
            var site=Find(siteId);
            return site==null?0:site.Fee??(UseEvacuationFee&&legacyEvacuationFee>0?legacyEvacuationFee:0);
        }
        private static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n)&&Math.Abs(n)<=1000000f;
        private static Point ReadPoint(JsonElement e)
        {
            float x=e.GetProperty("x").GetSingle(),y=e.GetProperty("y").GetSingle(),z=e.GetProperty("z").GetSingle(),h=e.GetProperty("heading").GetSingle();
            if(!Finite(x)||!Finite(y)||!Finite(z)||!Finite(h)||h<0||h>=360)throw new ArgumentException("Invalid parking point.");
            return new Point(x,y,z,h);
        }
        public static PublicParkingLayout Parse(string raw)
        {
            try
            {
                using var d=JsonDocument.Parse(raw);
                var root=d.RootElement;
                bool enabled=root.GetProperty("enabled").GetBoolean(),useFee=root.GetProperty("useEvacuationFee").GetBoolean();
                var sites=new List<Site>();
                foreach(var e in root.GetProperty("sites").EnumerateArray())
                {
                    int id=e.GetProperty("id").GetInt32();string name=e.GetProperty("name").GetString();
                    if(id<=0||sites.Any(x=>x.Id==id)||string.IsNullOrWhiteSpace(name)||name.Length>60||name.Any(char.IsControl)||sites.Count>=32)throw new ArgumentException("Invalid parking site.");
                    var booth=ReadPoint(e);var pads=new List<Pad>();
                    // Explicit trusted per-site radius accommodates owner-selected
                    // parking layouts. Omitted values retain the old 30m policy.
                    float maxPadDistance=e.TryGetProperty("maxPadDistance",out var radius)?radius.GetSingle():30f;
                    if(!Finite(maxPadDistance)||maxPadDistance<5f)throw new ArgumentException("Invalid configured parking radius.");
                    int? fee=e.TryGetProperty("fee",out var siteFee)?siteFee.GetInt32():(int?)null;
                    if(fee.HasValue&&fee.Value<=0)throw new ArgumentException("Invalid configured parking fee.");
                    foreach(var rawPad in e.GetProperty("pads").EnumerateArray())
                    {
                        int pid=rawPad.GetProperty("id").GetInt32();var pos=ReadPoint(rawPad);
                        double distance=booth.Distance(pos.X,pos.Y,pos.Z);
                        if(pid<=0||pads.Count>=32||pads.Any(p=>p.Id==pid||p.Position.Distance(pos.X,pos.Y,pos.Z)<6)||
                            sites.SelectMany(s=>s.Pads).Any(p=>p.Position.Distance(pos.X,pos.Y,pos.Z)<6)||
                            sites.Any(s=>s.Booth.Distance(pos.X,pos.Y,pos.Z)<5)||distance<5||distance>maxPadDistance||Math.Abs(pos.Z-booth.Z)>3)
                            throw new ArgumentException("Unsafe or duplicate parking pad.");
                        pads.Add(new Pad(pid,pos));
                    }
                    if(pads.Count==0||sites.Any(s=>s.Booth.Distance(booth.X,booth.Y,booth.Z)<60)||
                        sites.SelectMany(s=>s.Pads).Any(p=>p.Position.Distance(booth.X,booth.Y,booth.Z)<5))
                        throw new ArgumentException("Missing pads or overlapping booths.");
                    sites.Add(new Site(id,name,booth,maxPadDistance,fee,pads));
                }
                if(enabled&&(sites.Count==0||sites.Any(s=>!s.Fee.HasValue&&!useFee)))throw new ArgumentException("Public parking requires an explicit positive site fee or evacuation fee opt-in and verified pads.");
                return new PublicParkingLayout(enabled,useFee,sites);
            }
            catch(Exception e) when(e is JsonException||e is InvalidOperationException||e is KeyNotFoundException||e is FormatException||e is OverflowException)
            {throw new ArgumentException("Invalid public parking configuration.",e);}
        }
        public bool Matches(VehicleEvacSnapshot s)
        {
            var site=Find(s.PublicSite);var pad=site?.Pads.SingleOrDefault(p=>p.Id==s.PublicPad);
            return pad!=null&&pad.Position.X==s.X&&pad.Position.Y==s.Y&&pad.Position.Z==s.Z&&pad.Position.Heading==s.Heading&&
                (s.Destination==VehicleEvacDestination.PublicStoredParking||!site.Pads.Any(p=>p.Position.Distance(s.SourceX,s.SourceY,s.SourceZ)<=3));
        }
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
        public static bool Valid(VehicleEvacSnapshot s,PublicParkingLayout publicLayout=null,int legacyEvacuationFee=0)
        {
            var q=s?.Asset;
            bool stored=s?.Destination==VehicleEvacDestination.PublicStoredParking;
            bool isPublic=stored||s?.Destination==VehicleEvacDestination.PublicParking;
            if(!(stored?VehicleRepairStore.ValidStoredPublicAsset(q):isPublic?VehicleRepairStore.ValidPublicAsset(q):VehicleRepairStore.ValidAsset(q))||
                s.Dimension<0||!Finite(s.X)||!Finite(s.Y)||!Finite(s.Z)||!Finite(s.Heading))return false;
            if(stored)
            {
                if(s.SourceDimension!=-1||s.SourceX!=0||s.SourceY!=0||s.SourceZ!=0)return false;
            }
            else if(s.SourceDimension!=0||!Finite(s.SourceX)||!Finite(s.SourceY)||!Finite(s.SourceZ)||AlreadyAt(s.SourceX,s.SourceY,s.SourceZ,s.SourceDimension,s.X,s.Y,s.Z,s.Dimension))return false;
            if(isPublic)
            {
                int fee=publicLayout?.FeeFor(s.PublicSite,legacyEvacuationFee)??0;
                return fee>0&&q.Price==fee&&s.Dimension==0&&s.Slot==-1&&s.PublicSite>0&&s.PublicPad>0&&
                    (stored?!VehicleRepairStore.NeedsRepair(q.CacheHealth,q.CacheHealth):!VehicleRepairStore.NeedsRepair(q.NativeHealth,q.CacheHealth))&&publicLayout.Matches(s);
            }
            if(s.PublicSite!=0||s.PublicPad!=0)return false;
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
        private const string PublicShape="destination=2anddimension>0andslot>=0andposition_after=''androtation_after=''ordestinationin(1,3)anddimension=0andslot=-1andposition_after<>''androtation_after<>''ordestination=4andgarage_id=0anddimension=0andslot=-1andposition_after<>''androtation_after<>''";
        private const string StoredShape=PublicShape+"ordestination=5andgarage_id=0anddimension=0andslot=-1andposition_after<>''androtation_after<>''andsource_position=''andnative_health_before=-1anddb_position_before=''anddb_rotation_before=''";
        private static bool ExactSchema(ServerBD db,string dest,string shape)=>db!=null&&db.Execute<int>("SELECT COUNT(*) FROM information_schema.CHECK_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND TABLE_NAME='vehicle_evac_receipts' AND ((CONSTRAINT_NAME='destination' AND LOWER(REPLACE(REPLACE(CHECK_CLAUSE,' ',''),CHAR(96),''))=@dest) OR (CONSTRAINT_NAME='CONSTRAINT_3' AND LOWER(REPLACE(REPLACE(CHECK_CLAUSE,' ',''),CHAR(96),''))=@shape))",new DataParameter("dest",dest),new DataParameter("shape",shape))==2;
        public static bool StoredPublicSchemaReady(ServerBD db)=>ExactSchema(db,"destinationin(1,2,3,4,5)",StoredShape);
        public static bool PublicSchemaReady(ServerBD db)=>StoredPublicSchemaReady(db)||ExactSchema(db,"destinationin(1,2,3,4)",PublicShape);
        internal static bool NoGarageAssignment(ServerBD db,AdminClearVehicleSnapshot asset)=>db!=null&&asset!=null&&!AdminClearVehicleStore.PendingGarageSlot(db,asset.Id)&&
            AdminClearVehicleStore.ReadExternalGarages(db,new[]{asset},Array.Empty<AdminClearHouseSnapshot>()) is AdminClearGarageSnapshot[] garages&&garages.Length==0;
        // A paid stored receipt is not permission to bypass a conflicting
        // mechanic/fuel/impound/other writer that appeared before restart.
        private static bool OtherStoredPending(ServerBD db,int actor,int asset,string plate)=>
            VehicleRepairStore.HasPending(db,actor,asset,plate)||
            StationFuelStore.HasPending(db,actor,MechanicTargetKind.Personal,asset,0,plate)||GovernmentStationFuelStore.HasPending(db,actor,plate)||
            GasCanStore.HasPending(db,actor,MechanicTargetKind.Personal,asset,0,plate)||
            db.GetTable<MechanicServiceReceipt>().Any(r=>!r.Published&&(r.Buyer==actor||r.Seller==actor||r.VehicleId==asset||r.Plate.ToUpper().Trim()==plate))||
            db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND (buyer=@actor OR vehicle_id=@id OR UPPER(TRIM(plate))=@plate)",new DataParameter("actor",actor),new DataParameter("id",asset),new DataParameter("plate",plate))!=0||
            db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND (actor=@actor OR vehicle_id=@id OR UPPER(TRIM(plate))=@plate)",new DataParameter("actor",actor),new DataParameter("id",asset),new DataParameter("plate",plate))!=0||
            db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND (actor=@actor OR vehicle_id=@id OR UPPER(TRIM(plate))=@plate)",new DataParameter("actor",actor),new DataParameter("id",asset),new DataParameter("plate",plate))!=0||
            db.Execute<int>("SELECT COUNT(*) FROM org_evac_receipts WHERE published=0 AND (actor=@actor OR UPPER(TRIM(plate))=@plate)",new DataParameter("actor",actor),new DataParameter("plate",plate))!=0;
        // The last saved road position is not a live native vehicle. On
        // respawn (after garage restoration) or a parking request the game
        // thread verifies there is no handle or assignment. Clear only the
        // exact, valid durable location under the same owner/plate locks.
        public static bool ValidSavedRoadLocation(string position,string rotation)=>
            !string.IsNullOrWhiteSpace(position)&&!string.IsNullOrWhiteSpace(rotation)&&
            ReadVector(position,out _,out _,out _)&&ReadVector(rotation,out _,out _,out _);

        public static bool ReconcileOrphanedRoadLocation(ServerBD db,VehicleRepairSnapshot q,int cash,string position,string rotation)
        {
            if(db==null||!ValidSavedRoadLocation(position,rotation)||!VehicleRepairStore.ValidStoredPublicAsset(q)||
                q.CacheHealth<=0||!StoredPublicSchemaReady(db))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!VehicleRepairStore.LockScope(db,q,cash,out _,out var cars,out var car,true,true)||
                car.Position!=position||car.Rotation!=rotation||car.Health!=q.CacheHealth||car.Fuel!=q.Fuel||
                !NoGarageAssignment(db,q.Vehicle)||PurchaseStore.PlateUsedByFleet(db,q.Vehicle.Number)||
                OtherStoredPending(db,q.Actor,q.Vehicle.Id,PurchaseStore.CanonicalPlate(q.Vehicle.Number)))return false;
            // Deliberately no receipt, payment, spawn, repair or item changes.
            // A retry after success sees blank coordinates and cannot clear a
            // newly saved different location.
            if(cars.Where(v=>v.Position==position&&v.Rotation==rotation).Set(v=>v.Position,"").Set(v=>v.Rotation,"").Update()!=1)return false;
            tx.Commit();return true;
        }

        public static bool CanQuoteStored(ServerBD db,VehicleRepairSnapshot q)
        {
            if(db==null||!VehicleRepairStore.ValidStoredPublicAsset(q)||!StoredPublicSchemaReady(db)||!NoGarageAssignment(db,q.Vehicle))return false;
            var plate=PurchaseStore.CanonicalPlate(q.Vehicle.Number);
            var car=db.Vehicles.SingleOrDefault(v=>v.AutoId==q.Vehicle.Id);
            return AdminClearVehicleStore.Same(car,q.Vehicle)&&string.IsNullOrEmpty(car.Position)&&string.IsNullOrEmpty(car.Rotation)&&
                car.Health==q.CacheHealth&&car.Fuel==q.Fuel&&PurchaseStore.CountPlateVehicles(db,plate)==1&&
                !VehicleEvacStore.HasPending(db,q.Actor,q.Vehicle.Id,plate)&&!OtherStoredPending(db,q.Actor,q.Vehicle.Id,plate)&&
                !db.Auctions.Any(a=>a.Type==2&&a.ElementId==q.Vehicle.Id&&!a.IsEnd)&&!db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==q.Vehicle.Id&&t.IsEvac&&!t.Toggled);
        }
        public static VehicleEvacResult Settle(ServerBD db,VehicleEvacSnapshot s,Guid operation,int cash,DateTime now,PublicParkingLayout publicLayout=null,int legacyEvacuationFee=0)
        {
            if(db==null||!Valid(s,publicLayout,legacyEvacuationFee)||operation==Guid.Empty||cash<s.Asset.Price)return null;
            bool stored=s.Destination==VehicleEvacDestination.PublicStoredParking;
            bool isPublic=stored||s.Destination==VehicleEvacDestination.PublicParking;
            if(stored?!StoredPublicSchemaReady(db):isPublic&&!PublicSchemaReady(db))return null;
            var q=s.Asset;string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!VehicleRepairStore.LockScope(db,q,cash,out var chars,out var cars,out var car,isPublic,stored)||
                db.GetTable<VehicleEvacReceipt>().Any(r=>r.Operation==token))return null;
            if(stored&&(!string.IsNullOrEmpty(car.Position)||!string.IsNullOrEmpty(car.Rotation)||car.Health!=q.CacheHealth||car.Fuel!=q.Fuel||!NoGarageAssignment(db,q.Vehicle)||OtherStoredPending(db,q.Actor,q.Vehicle.Id,PurchaseStore.CanonicalPlate(q.Vehicle.Number))))return null;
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
                SourcePosition=stored?"":Vector(s.SourceX,s.SourceY,s.SourceZ),DestinationPosition=dest,DestinationRotation=rotation,PositionAfter=savedPosition,RotationAfter=savedRotation,
                HealthBefore=q.CacheHealth,NativeHealthBefore=q.NativeHealth,DbHealthBefore=car.Health,DbFuelBefore=car.Fuel,DbPositionBefore=car.Position??"",DbRotationBefore=car.Rotation??"",HealthAfter=1000,Fuel=q.Fuel,Published=false,Created=now};
            if(db.Insert(receipt)!=1)throw new InvalidOperationException("Vehicle evacuation receipt failed.");
            tx.Commit();return new VehicleEvacResult{Receipt=receipt};
        }
        private static IQueryable<VehicleEvacReceipt> ExactPending(ServerBD db,VehicleEvacReceipt r)=>db.GetTable<VehicleEvacReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.VehicleId==r.VehicleId&&x.Plate==r.Plate&&x.Owner==r.Owner&&x.Model==r.Model&&
                x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.Destination==r.Destination&&x.GarageId==r.GarageId&&x.Slot==r.Slot&&x.Dimension==r.Dimension&&
                x.SourcePosition==r.SourcePosition&&x.DestinationPosition==r.DestinationPosition&&x.DestinationRotation==r.DestinationRotation&&x.PositionAfter==r.PositionAfter&&x.RotationAfter==r.RotationAfter&&
                x.HealthBefore==r.HealthBefore&&x.NativeHealthBefore==r.NativeHealthBefore&&x.DbHealthBefore==r.DbHealthBefore&&x.DbFuelBefore==r.DbFuelBefore&&
                x.DbPositionBefore==r.DbPositionBefore&&x.DbRotationBefore==r.DbRotationBefore&&x.HealthAfter==r.HealthAfter&&x.Fuel==r.Fuel&&!x.Published);
        public static bool MarkPublished(ServerBD db,VehicleEvacReceipt r)=>db!=null&&r!=null&&!r.Published&&ExactPending(db,r).Set(x=>x.Published,true).Update()==1;
        // Startup-only revalidation; no second wallet write or receipt insert.
        public static bool CanRecoverStored(ServerBD db,VehicleEvacReceipt r,AdminClearVehicleSnapshot asset)
        {
            if(db==null||r==null||asset==null||r.Published||r.Destination!=(int)VehicleEvacDestination.PublicStoredParking||
                r.Actor<=0||r.VehicleId!=asset.Id||r.Plate!=asset.Number||r.Owner!=asset.Owner||r.Model!=asset.Model||r.SourcePosition!=""||
                r.NativeHealthBefore!=-1||r.DbPositionBefore!=""||r.DbRotationBefore!=""||r.PositionAfter!=r.DestinationPosition||r.RotationAfter!=r.DestinationRotation||
                !StoredPublicSchemaReady(db)||ExactPending(db,r).Count()!=1||!PublicStoredVehicleModels.TryGetClass(asset.Model,out int cls)||cls<0||cls>9)return false;
            var plate=PurchaseStore.CanonicalPlate(asset.Number);
            if(plate==null||PurchaseStore.CountPlateVehicles(db,plate)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||
                db.GetTable<VehicleEvacReceipt>().Any(x=>!x.Published&&x.Operation!=r.Operation&&(x.Actor==r.Actor||x.VehicleId==r.VehicleId||x.Plate.ToUpper().Trim()==plate))||
                OtherStoredPending(db,r.Actor,r.VehicleId,plate)||!NoGarageAssignment(db,asset)||db.Auctions.Any(a=>a.Type==2&&a.ElementId==r.VehicleId&&!a.IsEnd)||
                db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==r.VehicleId&&t.IsEvac&&!t.Toggled))return false;
            var c=db.Characters.SingleOrDefault(x=>x.Uuid==r.Actor&&!x.IsDelete);
            var car=db.Vehicles.SingleOrDefault(v=>v.AutoId==r.VehicleId);
            return c!=null&&c.Firstname+"_"+c.Lastname==r.Owner&&c.Money==r.CashAfter&&AdminClearVehicleStore.Same(car,asset)&&
                car.Health==r.HealthAfter&&car.Fuel==r.Fuel&&car.Position==r.PositionAfter&&car.Rotation==r.RotationAfter;
        }
    }
}
