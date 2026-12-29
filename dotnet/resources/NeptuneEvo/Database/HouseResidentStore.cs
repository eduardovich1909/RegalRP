using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class HouseResidentQuote
    {
        public int Actor,House,Garage,Type,BaseType,Upgrade;
        public long Epoch;
        public bool SelfLeave;
        public string Login,Owner,Target,Action,Rooms,Slots;
        public AdminClearVehicleSnapshot[] Cars;
        public HouseResidentVehicleCondition[] Interior=Array.Empty<HouseResidentVehicleCondition>();
    }
    public sealed class HouseResidentVehicleCondition
    {
        public int Id,Fuel;
        public float Dirt;
    }
    public sealed class HouseResidentPlan
    {
        public string Rooms,Slots;
        public int[] Removed;
    }
    public static class HouseResidentStore
    {
        public static HouseResidentPlan Plan(HouseResidentQuote q)
        {
            if(q==null||q.Actor<=0||q.House<0||q.Garage<=0||q.Type<0||q.Type>9||q.Epoch<0||string.IsNullOrWhiteSpace(q.Login)||string.IsNullOrWhiteSpace(q.Owner)||string.IsNullOrWhiteSpace(q.Target)||
                string.Equals(q.Owner,q.Target,StringComparison.OrdinalIgnoreCase)||(q.Action!="isPark"&&q.Action!="isFurniture"&&q.Action!="dell")||q.SelfLeave&&q.Action!="dell")return null;
            var rooms=StateHousePurchaseStore.ParseRoommates(q.Rooms);var slots=AdminClearVehicleStore.ParseSlots(q.Slots);
            var capacity=HouseSaleStore.Capacity(q.Upgrade==-1?q.BaseType:q.Upgrade);
            if(rooms==null||!rooms.TryGetValue(q.Target,out var target)||slots==null||capacity<=0||slots.Keys.Any(k=>k>=capacity)||slots.Values.Distinct().Count()!=slots.Count||
                q.Cars==null||q.Cars.Any(x=>x==null||x.Id<=0||PurchaseStore.CanonicalPlate(x.Number)==null||string.IsNullOrWhiteSpace(x.Owner)||string.IsNullOrWhiteSpace(x.Model))||
                !q.Cars.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(slots.Values.OrderBy(x=>x)))return null;
            var fields=new Dictionary<string,object>(StringComparer.Ordinal);var canonical=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var field in target.EnumerateObject())
            {
                if(!canonical.Add(field.Name)||!fields.TryAdd(field.Name,field.Value)||string.Equals(field.Name,"isPark",StringComparison.OrdinalIgnoreCase)&&field.Name!="isPark"||string.Equals(field.Name,"isFurniture",StringComparison.OrdinalIgnoreCase)&&field.Name!="isFurniture")return null;
            }
            bool Flag(string name,out bool value)
            {
                value=false;if(!fields.TryGetValue(name,out var raw))return true;
                if(!(raw is JsonElement json)||(json.ValueKind!=JsonValueKind.True&&json.ValueKind!=JsonValueKind.False))return false;
                value=json.GetBoolean();return true;
            }
            if(!Flag("isPark",out var park)||!Flag("isFurniture",out var furniture))return null;
            bool release=q.Action=="dell"||q.Action=="isPark"&&park;
            var removed=release?q.Cars.Where(x=>x.Owner==q.Target).Select(x=>x.Id).OrderBy(x=>x).ToArray():Array.Empty<int>();
            if(q.Interior==null||q.Interior.Any(x=>x==null||!removed.Contains(x.Id)||x.Fuel<0||x.Fuel>500||float.IsNaN(x.Dirt)||float.IsInfinity(x.Dirt)||x.Dirt<0||x.Dirt>15)||q.Interior.Select(x=>x.Id).Distinct().Count()!=q.Interior.Length)return null;
            if(release&&q.Cars.Any(x=>string.Equals(x.Owner,q.Target,StringComparison.OrdinalIgnoreCase)&&x.Owner!=q.Target))return null;
            var roomAfter=rooms.ToDictionary(x=>x.Key,x=>(object)x.Value,StringComparer.Ordinal);
            if(q.Action=="dell")roomAfter.Remove(q.Target);
            else {fields[q.Action]=q.Action=="isPark"?!park:!furniture;roomAfter[q.Target]=fields;}
            return new HouseResidentPlan{Rooms=JsonSerializer.Serialize(roomAfter),Slots=JsonSerializer.Serialize(slots.Where(x=>!removed.Contains(x.Value)).ToDictionary(x=>x.Key,x=>x.Value)),Removed=removed};
        }
        public static HouseResidentPlan Apply(ServerBD db,HouseResidentQuote q)
        {
            var plan=Plan(q);if(db==null||plan==null)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete);if(chars.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1)return null;
            var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=(q.SelfLeave?q.Target:q.Owner)||(c.Demorgan??0)>0)return null;
            var house=db.Houses.Where(x=>x.Id==q.House.ToString());if(house.Set(x=>x.Id,x=>x.Id).Update()!=1)return null;
            var h=house.Single();if(h.Owner!=q.Owner||h.Type!=q.Type||h.Garage!=q.Garage||q.SelfLeave&&db.Houses.Any(x=>x.Owner==q.Target)||db.Houses.Count(x=>x.Owner==q.Owner)!=1||db.Houses.Count(x=>x.Garage==q.Garage)!=1||
                !OrgVehicleGovSaleStore.JsonEqual(h.Roommates,q.Rooms)||db.Auctions.Any(x=>x.Type==0&&x.ElementId==q.House&&!x.IsEnd)||
                HouseUpgradeStore.HasPending(db,q.House,q.Actor)||GarageUpgradeStore.HasPending(db,q.Actor,q.House,q.Garage,login)||FurnitureTradeStore.HasPending(db,q.Actor,q.House)||
                db.Execute<int>("SELECT (SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM state_house_purchase_receipts WHERE published=0 AND (house_id=@house OR prior_house_id=@house))+(SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM house_invite_receipts WHERE published=0 AND house_id=@house)",new DataParameter("house",q.House))!=0)return null;
            var garage=db.Garages.Where(x=>x.Id==q.Garage);if(garage.Set(x=>x.Id,x=>x.Id).Update()!=1)return null;
            var g=garage.Single();if(g.Type!=q.BaseType||g.Upgraded!=q.Upgrade||!OrgVehicleGovSaleStore.JsonEqual(g.CarSlots,q.Slots))return null;
            foreach(var asset in q.Cars.OrderBy(x=>x.Id))
            {
                var rows=db.Vehicles.Where(x=>x.AutoId==asset.Id);if(rows.Set(x=>x.Keynum,x=>x.Keynum).Update()!=1||!AdminClearVehicleStore.Same(rows.Single(),asset))return null;
                if(!plan.Removed.Contains(asset.Id))continue;
                var plate=PurchaseStore.CanonicalPlate(asset.Number);
                if(!PurchaseStore.AcquirePlateMutex(db,plate)||PurchaseStore.CountPlateVehicles(db,plate)!=1||db.Execute<int>("SELECT COUNT(*) FROM orgvehicles WHERE UPPER(TRIM(number))=@plate",new DataParameter("plate",plate))!=0||
                    db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new DataParameter("plate",plate))!=0||AdminClearVehicleStore.PendingGarageSlot(db,asset.Id)||db.Auctions.Any(x=>x.Type==2&&x.ElementId==asset.Id&&!x.IsEnd)||
                    StationFuelStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,asset.Id,0,plate)||GasCanStore.HasPending(db,q.Actor,MechanicTargetKind.Personal,asset.Id,0,plate)||VehicleRepairStore.HasPending(db,q.Actor,asset.Id,plate)||VehicleEvacStore.HasPending(db,q.Actor,asset.Id,plate)||
                    db.GetTable<VehicleTuningReceipt>().Any(x=>!x.Published&&x.VehicleId==asset.Id)||db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&x.VehicleId==asset.Id))return null;
                var condition=q.Interior.SingleOrDefault(x=>x.Id==asset.Id);
                if(condition!=null&&rows.Set(x=>x.Fuel,condition.Fuel).Set(x=>x.Dirt,condition.Dirt).Update()!=1)throw new InvalidOperationException("Resident interior vehicle snapshot changed.");
            }
            if(house.Set(x=>x.Roommates,plan.Rooms).Update()!=1)throw new InvalidOperationException("House resident state changed.");
            if(plan.Removed.Length>0&&garage.Set(x=>x.CarSlots,plan.Slots).Update()!=1)throw new InvalidOperationException("House resident garage slots changed.");
            tx.Commit();return plan;
        }
    }
}
