using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class AdminClearHouseSnapshot
    {
        public HouseReleaseSnapshot Asset;
        public bool FurniturePresent;
        public string Furniture,FurnitureData,FurnitureAccess;
    }
    public sealed class AdminClearInventorySnapshot
    {
        public ItemsData[] Rows {get;set;}
        public string[] Locations {get;set;}
    }
    public static class AdminClearInventoryStore
    {
        private const int Bag=-5,Sim=271,Plate=272;

        private static int[] FurnitureIds(string raw)
        {
            if(string.IsNullOrEmpty(raw))return Array.Empty<int>();
            try
            {
                using var doc=JsonDocument.Parse(raw);
                if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
                var ids=new HashSet<int>();
                foreach(var entry in doc.RootElement.EnumerateObject())
                    if(!int.TryParse(entry.Name,NumberStyles.None,CultureInfo.InvariantCulture,out int id)||id<0||
                        entry.Name!=id.ToString(CultureInfo.InvariantCulture)||!ids.Add(id)||entry.Value.ValueKind!=JsonValueKind.Object)return null;
                return ids.OrderBy(x=>x).ToArray();
            }
            catch(JsonException){return null;}
        }

        // Every storage name is derived from the exact property/furniture
        // snapshot or a physical bag already in the authorized source scope.
        // Never treat arbitrary prefix matches as authority to erase items.
        public static AdminClearInventorySnapshot ReadScope(ServerBD db,int uuid,IReadOnlyList<AdminClearHouseSnapshot> houses,IReadOnlyList<AdminClearVehicleSnapshot> vehicles=null)
            =>ReadScopeCore(uuid,houses,vehicles,db,true);

        // A vehicle sale keeps the trunk intact; only the vehicle container
        // and its physical nested bags are relevant, not the seller's wallet inventory.
        public static AdminClearInventorySnapshot ReadVehicleScope(ServerBD db,AdminClearVehicleSnapshot vehicle)=>
            vehicle==null?null:ReadScopeCore(0,Array.Empty<AdminClearHouseSnapshot>(),new[]{vehicle},db,false);

        private static AdminClearInventorySnapshot ReadScopeCore(int uuid,IReadOnlyList<AdminClearHouseSnapshot> houses,
            IReadOnlyList<AdminClearVehicleSnapshot> vehicles,ServerBD db,bool personalScope)
        {
            if(personalScope&&uuid<=0||houses==null)return null;
            var names=new HashSet<string>(StringComparer.Ordinal);
            var queue=new Queue<string>();
            if(personalScope){string personal="char_"+uuid;names.Add(personal);queue.Enqueue(personal);}
            foreach(var h in houses)
            {
                if(h?.Asset==null)return null;
                var furniture=FurnitureIds(h.Furniture);
                if(furniture==null||!h.FurniturePresent&&furniture.Length!=0)return null;
                string prefix=$"furniture_{h.Asset.Id}_";
                var allowed=furniture.Select(id=>prefix+id).ToHashSet(StringComparer.Ordinal);
                if(db.ItemsData.Where(i=>i.DataId.StartsWith(prefix)).Select(i=>i.DataId).Distinct().ToList().Any(n=>!allowed.Contains(n)))return null;
                foreach(string name in allowed)
                {
                    if(!names.Add(name))return null;
                    queue.Enqueue(name);
                }
            }
            foreach(var v in vehicles??Array.Empty<AdminClearVehicleSnapshot>())
            {
                if(v==null||v.Id<=0||PurchaseStore.CanonicalPlate(v.Number)==null)return null;
                string id=v.Id.ToString(CultureInfo.InvariantCulture),trunk="vehicle_"+id,plate=PurchaseStore.CanonicalPlate(v.Number);
                // Numeric plates may alias another SQL-id trunk. Refuse even
                // case/space variants of a legacy alias rather than erase it.
                if(db.Execute<int>("SELECT COUNT(*) FROM items_data WHERE UPPER(LEFT(data_id,8))='VEHICLE_' AND UPPER(TRIM(SUBSTRING(data_id,9))) IN (@plate,@id) AND BINARY data_id<>@trunk",
                    new DataParameter("plate",plate),new DataParameter("id",id),new DataParameter("trunk",trunk))!=0||
                    db.ItemsData.Any(i=>i.DataId==trunk)&&db.Execute<int>("SELECT COUNT(*) FROM vehicles WHERE TRIM(number)=@id AND auto_id<>@vehicle",
                    new DataParameter("id",id),new DataParameter("vehicle",v.Id))!=0)return null;
                if(!names.Add(trunk))return null;
                queue.Enqueue(trunk);
            }
            var rows=new List<ItemsData>();var ids=new HashSet<int>();
            var slots=new HashSet<(string,string,short)>();
            while(queue.Count>0)
            {
                string name=queue.Dequeue();
                foreach(var row in db.ItemsData.Where(i=>i.DataId==name).ToList())
                {
                    if(row.DataId!=name||row.AutoId<=0||!ids.Add(row.AutoId)||!row.ItemId.HasValue||row.ItemId==0||
                        !row.ItemCount.HasValue||row.ItemCount<=0||!row.SlotId.HasValue||row.SlotId<0||
                        string.IsNullOrWhiteSpace(row.Location)||row.Location=="trade"||!slots.Add((name,row.Location,row.SlotId.Value))||
                        name.StartsWith("furniture_",StringComparison.Ordinal)&&row.Location!="furniture"||
                        name.StartsWith("backpack_",StringComparison.Ordinal)&&row.Location!="backpack"||
                        name.StartsWith("vehicle_",StringComparison.Ordinal)&&row.Location!="vehicle")return null;
                    rows.Add(row);
                    if(row.ItemId==Bag)
                    {
                        if(row.ItemCount!=1)return null;
                        string bag="backpack_"+row.AutoId;
                        if(!names.Add(bag))return null;
                        queue.Enqueue(bag);
                    }
                    if(rows.Count>10000||names.Count>10000)return null;
                }
            }
            return new AdminClearInventorySnapshot{Rows=rows.OrderBy(r=>r.AutoId).ToArray(),Locations=names.OrderBy(x=>x,StringComparer.Ordinal).ToArray()};
        }

        public static bool Same(ItemsData a,ItemsData b)=>a!=null&&b!=null&&a.AutoId==b.AutoId&&a.DataId==b.DataId&&
            a.Location==b.Location&&a.SlotId==b.SlotId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&a.ItemData==b.ItemData;
        internal static bool Matches(ItemsData[] actual,ItemsData[] expected)
        {
            if(actual==null||expected==null||actual.Length!=expected.Length||expected.Any(i=>i==null)||
                expected.Select(i=>i.AutoId).Distinct().Count()!=expected.Length)return false;
            return actual.OrderBy(i=>i.AutoId).Zip(expected.OrderBy(i=>i.AutoId),Same).All(x=>x);
        }

        internal static bool LockIdentifiers(ServerBD db,int installed,ItemsData[] rows,AdminClearVehicleSnapshot[] vehicles,out int[] sims,out string[] plates)
        {
            sims=Array.Empty<int>();plates=Array.Empty<string>();
            var simNumbers=new HashSet<int>();var plateNumbers=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in rows)
            {
                if(row.ItemId==Sim)
                {
                    if(row.ItemCount!=1||!int.TryParse(row.ItemData,out int number)||number==installed||
                        !PurchaseStore.ValidSimNumber(number)||!simNumbers.Add(number))return false;
                }
                else if(row.ItemId==Plate)
                {
                    string key=PurchaseStore.CanonicalPlate(row.ItemData);
                    if(row.ItemCount!=1||key==null||!plateNumbers.Add(key))return false;
                }
            }
            foreach(int number in simNumbers.Concat(installed>0?new[]{installed}:Array.Empty<int>()).OrderBy(x=>x))
                if(!PurchaseStore.AcquireSimMutex(db,number))return false;
            var vehiclePlates=vehicles.Select(v=>PurchaseStore.CanonicalPlate(v.Number)).ToHashSet(StringComparer.Ordinal);
            if(vehiclePlates.Count!=vehicles.Length||vehiclePlates.Contains(null)||vehiclePlates.Overlaps(plateNumbers))return false;
            foreach(string plate in plateNumbers.Concat(vehiclePlates).OrderBy(x=>x,StringComparer.Ordinal))
                if(!PurchaseStore.AcquirePlateMutex(db,plate))return false;
            if(installed>0&&(db.Characters.Count(c=>c.Sim==installed)!=1||PurchaseStore.CountSimItems(db,installed)!=0||
                PurchaseStore.HasPendingSim(db,installed)))return false;
            foreach(int number in simNumbers)
                if(db.Characters.Any(c=>c.Sim==number)||PurchaseStore.CountSimItems(db,number)!=1||PurchaseStore.HasPendingSim(db,number))return false;
            foreach(string plate in plateNumbers)
                if(PurchaseStore.CountPlateVehicles(db,plate)!=0||PurchaseStore.CountPlateItems(db,plate)!=1)return false;
            foreach(string plate in vehiclePlates)
                if(PurchaseStore.CountPlateVehicles(db,plate)!=1||PurchaseStore.CountPlateItems(db,plate)!=0)return false;
            sims=simNumbers.OrderBy(x=>x).ToArray();plates=plateNumbers.Concat(vehiclePlates).OrderBy(x=>x,StringComparer.Ordinal).ToArray();return true;
        }

        internal static bool DeleteWithinTransaction(ServerBD db,ItemsData[] rows)
        {
            foreach(var row in rows.OrderBy(r=>r.AutoId))
            {
                var query=db.ItemsData.Where(i=>i.AutoId==row.AutoId);
                if(query.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1||!Same(query.Single(),row))return false;
                db.Notes.Where(n=>n.ItemId==row.AutoId).Delete();
                if(query.Delete()!=1)throw new InvalidOperationException("Bulk reset inventory row changed.");
            }
            return true;
        }
    }
}
