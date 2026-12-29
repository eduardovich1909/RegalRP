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
    public sealed class AdminClearVehicleSnapshot
    {
        public int Id,KeyNum;
        public string Owner,Number,Model;
    }
    public sealed class AdminClearGarageSnapshot
    {
        public int Id,BaseType,Upgrade;
        public string Slots;
    }
    public static class AdminClearVehicleStore
    {
        public static bool Same(Vehicles row,AdminClearVehicleSnapshot s)=>row!=null&&s!=null&&
            row.AutoId==s.Id&&row.Holder==s.Owner&&row.Number==s.Number&&row.Model==s.Model&&row.Keynum==s.KeyNum;

        // System.Text.Json in the production .NET Core 3.1 runtime only
        // supports string dictionary keys. Preserve the existing numeric JSON
        // object names exactly, without culture-dependent formatting.
        public static string SerializeSlots(IEnumerable<KeyValuePair<int,int>> slots)
            =>JsonSerializer.Serialize(slots.ToDictionary(x=>x.Key.ToString(CultureInfo.InvariantCulture),x=>x.Value,StringComparer.Ordinal));

        public static Dictionary<int,int> ParseSlots(string raw)
        {
            if(raw==null)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);
                if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
                var slots=new Dictionary<int,int>();
                foreach(var entry in doc.RootElement.EnumerateObject())
                    if(!int.TryParse(entry.Name,NumberStyles.None,CultureInfo.InvariantCulture,out int slot)||slot<0||
                        entry.Name!=slot.ToString(CultureInfo.InvariantCulture)||entry.Value.ValueKind!=JsonValueKind.Number||
                        !entry.Value.TryGetInt32(out int id)||id<=0||!slots.TryAdd(slot,id))return null;
                return slots;
            }
            catch(JsonException){return null;}
        }

        internal static bool PendingGarageSlot(ServerBD db,int vehicleId)
        {
            if(db==null||vehicleId<=0||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND vehicle_id=@id",new LinqToDB.Data.DataParameter("id",vehicleId))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND vehicle_id=@id",new LinqToDB.Data.DataParameter("id",vehicleId))!=0)return true;
            foreach(string raw in db.Query<string>("SELECT slots_after FROM garage_upgrade_receipts WHERE published=0"))
            {
                var slots=ParseSlots(raw);if(slots==null||slots.ContainsValue(vehicleId))return true;
            }
            return false;
        }

        public static AdminClearGarageSnapshot[] ReadExternalGarages(ServerBD db,AdminClearVehicleSnapshot[] vehicles,AdminClearHouseSnapshot[] homes)
        {
            if(vehicles.Length==0)return Array.Empty<AdminClearGarageSnapshot>();
            var ids=vehicles.Select(v=>v.Id).ToHashSet();
            var owned=homes.Where(h=>h.Asset.GarageId>0).Select(h=>h.Asset.GarageId).ToHashSet();
            var result=new List<AdminClearGarageSnapshot>();
            foreach(var garage in db.Garages.ToList())
            {
                var slots=ParseSlots(garage.CarSlots);
                if(slots==null)return null;
                if(!slots.Values.Any(ids.Contains)||owned.Contains(garage.Id))continue;
                if(db.Houses.Count(h=>h.Garage==garage.Id)>1)return null;
                result.Add(new AdminClearGarageSnapshot{Id=garage.Id,BaseType=garage.Type,Upgrade=garage.Upgraded,Slots=garage.CarSlots});
            }
            return result.OrderBy(g=>g.Id).ToArray();
        }

        internal static bool LockScope(ServerBD db,AdminClearCoreSnapshot s)
        {
            var ids=s.Vehicles.Select(v=>v.Id).OrderBy(x=>x).ToArray();
            if(db.Vehicles.Any(v=>v.Holder==s.Owner+"_Auction")||
                !db.Vehicles.Where(v=>v.Holder==s.Owner).Select(v=>v.AutoId).ToList().OrderBy(x=>x).SequenceEqual(ids))return false;
            foreach(var vehicle in s.Vehicles.OrderBy(v=>v.Id))
            {
                var q=db.Vehicles.Where(v=>v.AutoId==vehicle.Id);
                if(q.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!Same(q.Single(),vehicle)||PendingGarageSlot(db,vehicle.Id)||
                    db.Auctions.Any(a=>!a.IsEnd&&a.Type==2&&a.ElementId==vehicle.Id))return false;
            }
            var actual=ReadExternalGarages(db,s.Vehicles,s.Houses);
            if(actual==null||actual.Length!=s.ExternalGarages.Length)return false;
            foreach(var pair in actual.Zip(s.ExternalGarages.OrderBy(g=>g.Id),(a,b)=>(a,b)))
            {
                var (a,b)=pair;
                if(a.Id!=b.Id||a.BaseType!=b.BaseType||a.Upgrade!=b.Upgrade||a.Slots!=b.Slots)return false;
                var q=db.Garages.Where(g=>g.Id==a.Id);
                if(q.Set(g=>g.CarSlots,g=>g.CarSlots).Update()!=1)return false;
                var saved=q.Single();
                if(saved.CarSlots!=a.Slots||saved.Type!=a.BaseType||saved.Upgraded!=a.Upgrade)return false;
            }
            return true;
        }

        internal static bool DeleteWithinTransaction(ServerBD db,AdminClearCoreSnapshot s)
        {
            var ids=s.Vehicles.Select(v=>v.Id).ToHashSet();
            foreach(var garage in s.ExternalGarages)
            {
                var slots=ParseSlots(garage.Slots);
                if(slots==null)return false;
                var left=slots.Where(slot=>!ids.Contains(slot.Value)).ToDictionary(x=>x.Key,x=>x.Value);
                if(db.Garages.Where(g=>g.Id==garage.Id).Set(g=>g.CarSlots,SerializeSlots(left)).Update()!=1)return false;
            }
            foreach(var v in s.Vehicles.OrderBy(x=>x.Id))
                if(db.Vehicles.Where(row=>row.AutoId==v.Id).Delete()!=1)return false;
            return true;
        }
    }
}
