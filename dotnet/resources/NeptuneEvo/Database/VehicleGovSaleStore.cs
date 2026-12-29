using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class VehicleGovSaleSnapshot
    {
        public int Uuid, MarketPrice, Vip, Amount;
        public string Login;
        public AdminClearVehicleSnapshot Vehicle;
        public AdminClearGarageSnapshot[] ReferencedGarages=Array.Empty<AdminClearGarageSnapshot>();
    }

    public sealed class VehicleGovSaleIntent
    {
        public Guid Token {get;}=Guid.NewGuid();
        public int Uuid {get;}
        public string Login {get;}
        public int VehicleId {get;}
        public int KeyNum {get;}
        public string Owner {get;}
        public string Number {get;}
        public string Model {get;}
        public int MarketPrice {get;}
        public int Vip {get;}
        public int Amount {get;}
        public DateTime Expires {get;}
        private readonly object Account,Character,Session,Asset;
        private readonly long Epoch;

        internal VehicleGovSaleIntent(VehicleGovSaleSnapshot s,object account,object character,object session,object asset,long epoch,DateTime now)
        {
            Uuid=s.Uuid;Login=s.Login;VehicleId=s.Vehicle.Id;KeyNum=s.Vehicle.KeyNum;
            Owner=s.Vehicle.Owner;Number=s.Vehicle.Number;Model=s.Vehicle.Model;
            MarketPrice=s.MarketPrice;Vip=s.Vip;Amount=s.Amount;Expires=now.AddMinutes(2);
            Account=account;Character=character;Session=session;Asset=asset;Epoch=epoch;
        }
        internal bool Actor(object account,object character,object session)=>
            ReferenceEquals(Account,account)&&ReferenceEquals(Character,character)&&ReferenceEquals(Session,session);
        public bool Matches(VehicleGovSaleSnapshot s,object account,object character,object session,object asset,long epoch,DateTime now)=>
            VehicleGovSaleStore.ValidQuote(s)&&now<Expires&&Actor(account,character,session)&&ReferenceEquals(Asset,asset)&&Epoch==epoch&&
            Uuid==s.Uuid&&Login==s.Login&&VehicleId==s.Vehicle.Id&&Owner==s.Vehicle.Owner&&Number==s.Vehicle.Number&&
            Model==s.Vehicle.Model&&KeyNum==s.Vehicle.KeyNum&&MarketPrice==s.MarketPrice&&Vip==s.Vip&&Amount==s.Amount;
    }

    public sealed class VehicleGovSaleIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,VehicleGovSaleIntent> Pending=new Dictionary<int,VehicleGovSaleIntent>();
        public VehicleGovSaleIntent Issue(VehicleGovSaleSnapshot s,object account,object character,object session,object asset,long epoch,DateTime now)
        {
            if(!VehicleGovSaleStore.ValidQuote(s)||account==null||character==null||session==null||asset==null)return null;
            lock(Gate)
            {
                foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())Pending.Remove(k);
                var intent=new VehicleGovSaleIntent(s,account,character,session,asset,epoch,now);
                Pending[s.Uuid]=intent;
                return intent;
            }
        }
        public VehicleGovSaleIntent Take(int uuid,Guid token,object account,object character,object session,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Token!=token||!intent.Actor(account,character,session))return null;
                Pending.Remove(uuid);
                return now<intent.Expires?intent:null;
            }
        }
    }

    public sealed class VehicleGovSaleResult
    {
        public PayoutRow Payout {get;set;}
        public Dictionary<int,Dictionary<int,int>> Garages {get;set;}
    }

    public static class VehicleGovSaleStore
    {
        // Preserve the existing REGAL rates, not a quoted scrapyard replica.
        public static int Compensation(int marketPrice,int vip)=>PropertySaleRules.Compensation(marketPrice,vip);
        internal static bool ValidQuote(VehicleGovSaleSnapshot s)=>s!=null&&s.Uuid>0&&!string.IsNullOrWhiteSpace(s.Login)&&
            s.Vehicle!=null&&s.Vehicle.Id>0&&s.Vehicle.KeyNum>=0&&!string.IsNullOrWhiteSpace(s.Vehicle.Owner)&&
            !string.IsNullOrWhiteSpace(s.Vehicle.Model)&&PurchaseStore.CanonicalPlate(s.Vehicle.Number)!=null&&
            s.Amount>0&&s.Amount==Compensation(s.MarketPrice,s.Vip);
        internal static bool IsTrunkName(string location,int id,string number)
        {
            if(string.IsNullOrEmpty(location)||!location.StartsWith("vehicle_",StringComparison.OrdinalIgnoreCase))return false;
            string suffix=location.Substring(8).Trim();
            return string.Equals(suffix,id.ToString(System.Globalization.CultureInfo.InvariantCulture),StringComparison.Ordinal)||
                string.Equals(suffix,PurchaseStore.CanonicalPlate(number),StringComparison.OrdinalIgnoreCase);
        }
        public static string Source(int id,Guid token)=>$"vehicle-gov:{id}:{token:D}";
        private static bool SameGarage(AdminClearGarageSnapshot a,AdminClearGarageSnapshot b)=>a!=null&&b!=null&&
            a.Id==b.Id&&a.BaseType==b.BaseType&&a.Upgrade==b.Upgrade&&a.Slots==b.Slots;

        public static VehicleGovSaleResult Release(ServerBD db,VehicleGovSaleSnapshot s,Guid operation)
        {
            if(!ValidQuote(s)||operation==Guid.Empty||s.ReferencedGarages==null||s.ReferencedGarages.Any(g=>g==null)||
                s.ReferencedGarages.Select(g=>g.Id).Distinct().Count()!=s.ReferencedGarages.Length)return null;
            string source=Source(s.Vehicle.Id,operation);
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,s.Login);
            if(login==null)return null;
            var account=db.Accounts.Where(a=>a.Login==login);
            if(account.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1)return null;
            var a=account.Single();
            if(!PropertySaleRules.AccountOwns(a,s.Uuid)||a.Viplvl!=s.Vip)return null;
            var character=db.Characters.Where(c=>c.Uuid==s.Uuid&&!c.IsDelete);
            if(character.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var c=character.Single();
            if(c.Firstname+"_"+c.Lastname!=s.Vehicle.Owner||(c.Demorgan??0)>0||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Uuid||r.Second==s.Uuid)))return null;
            var vehicle=db.Vehicles.Where(v=>v.AutoId==s.Vehicle.Id);
            if(vehicle.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!AdminClearVehicleStore.Same(vehicle.Single(),s.Vehicle)||
                db.Auctions.Any(r=>!r.IsEnd&&r.Type==2&&r.ElementId==s.Vehicle.Id)||
                db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==s.Vehicle.Id&&!t.Toggled))return null;
            string plate=PurchaseStore.CanonicalPlate(s.Vehicle.Number);
            if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||AdminClearVehicleStore.PendingGarageSlot(db,s.Vehicle.Id)||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PurchaseStore.CountPlateVehicles(db,plate)!=1||
                PurchaseStore.CountPlateItems(db,plate)!=0||db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;

            // Exact referenced garage set, then rows in a deterministic order.
            var expected=s.ReferencedGarages.OrderBy(g=>g.Id).ToArray();
            AdminClearGarageSnapshot[] ReadRefs()=>AdminClearVehicleStore.ReadExternalGarages(db,new[]{s.Vehicle},Array.Empty<AdminClearHouseSnapshot>());
            var actual=ReadRefs();
            if(actual==null||actual.Length!=expected.Length||!actual.Zip(expected,SameGarage).All(v=>v))return null;
            var left=new Dictionary<int,Dictionary<int,int>>();
            foreach(var saved in expected)
            {
                var query=db.Garages.Where(g=>g.Id==saved.Id);
                if(query.Set(g=>g.CarSlots,g=>g.CarSlots).Update()!=1)return null;
                var row=query.Single();
                if(row.Type!=saved.BaseType||row.Upgraded!=saved.Upgrade||row.CarSlots!=saved.Slots)return null;
                var slots=AdminClearVehicleStore.ParseSlots(row.CarSlots);
                if(slots==null||!slots.Values.Contains(s.Vehicle.Id))return null;
                left.Add(saved.Id,slots.Where(pair=>pair.Value!=s.Vehicle.Id).ToDictionary(pair=>pair.Key,pair=>pair.Value));
            }
            var rechecked=ReadRefs();
            if(rechecked==null||rechecked.Length!=expected.Length||!rechecked.Zip(expected,SameGarage).All(v=>v))return null;

            // Never destroy a player's trunk or nested bags. ReadVehicleScope also
            // identifies legacy plate aliases and malformed/conflicting containers.
            var trunk=AdminClearInventoryStore.ReadVehicleScope(db,s.Vehicle);
            if(trunk==null||trunk.Rows.Length!=0||trunk.Locations.Length!=1||
                trunk.Locations[0]!="vehicle_"+s.Vehicle.Id)return null;

            foreach(var garage in left)
                if(db.Garages.Where(g=>g.Id==garage.Key).Set(g=>g.CarSlots,AdminClearVehicleStore.SerializeSlots(garage.Value)).Update()!=1)
                    throw new InvalidOperationException("Government vehicle garage removal failed.");
            if(vehicle.Delete()!=1)throw new InvalidOperationException("Government vehicle deletion failed.");
            var payout=PayoutStore.Enqueue(db,source,s.Uuid,s.Amount,false,"government vehicle sale");
            if(payout==null||payout.Settled)throw new InvalidOperationException("Government vehicle payout receipt failed.");
            tx.Commit();
            return new VehicleGovSaleResult{Payout=payout,Garages=left};
        }
    }
}
