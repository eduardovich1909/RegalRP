using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class VehicleSaleSnapshot
    {
        public int Seller,Buyer,Price,MaxCars;
        public string SellerName,BuyerName,SellerLogin,BuyerLogin,BuyerHouse;
        public AdminClearVehicleSnapshot Vehicle;
        public AdminClearGarageSnapshot BuyerGarage;
        public string[] BuyerHouses=Array.Empty<string>();
        public AdminClearGarageSnapshot[] ReferencedGarages=Array.Empty<AdminClearGarageSnapshot>();
    }
    public sealed class VehicleSaleResult
    {
        public ItemsData Key;
        public int KeyNum;
        public Dictionary<int,Dictionary<int,int>> Garages;
    }
    public sealed class VehicleSaleIntent
    {
        public Guid Token {get;}=Guid.NewGuid();
        public int Seller {get;}
        public int Buyer {get;}
        public string SellerName {get;}
        public string BuyerName {get;}
        public string SellerLogin {get;}
        public string BuyerLogin {get;}
        public int Price {get;}
        public int VehicleId {get;}
        public int KeyNum {get;}
        public string Number {get;}
        public string Model {get;}
        public DateTime Expires {get;}
        private readonly object SellerSession, BuyerSession, Car;
        private readonly long Epoch;
        internal VehicleSaleIntent(VehicleSaleSnapshot s,object seller,object buyer,object car,long epoch,DateTime now)
        {
            Seller=s.Seller;Buyer=s.Buyer;SellerName=s.SellerName;BuyerName=s.BuyerName;SellerLogin=s.SellerLogin;BuyerLogin=s.BuyerLogin;Price=s.Price;
            VehicleId=s.Vehicle.Id;KeyNum=s.Vehicle.KeyNum;Number=s.Vehicle.Number;Model=s.Vehicle.Model;
            SellerSession=seller;BuyerSession=buyer;Car=car;Epoch=epoch;Expires=now.AddMinutes(2);
        }
        public bool Matches(object seller,object buyer,object car,long epoch)=>
            ReferenceEquals(SellerSession,seller)&&ReferenceEquals(BuyerSession,buyer)&&ReferenceEquals(Car,car)&&Epoch==epoch;
    }
    public sealed class VehicleSaleIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,VehicleSaleIntent> Pending=new Dictionary<int,VehicleSaleIntent>();
        public VehicleSaleIntent Issue(VehicleSaleSnapshot s,object seller,object buyer,object car,long epoch,DateTime now)
        {
            if(!VehicleSaleStore.ValidQuote(s)||seller==null||buyer==null||car==null||ReferenceEquals(seller,buyer))return null;
            lock(Gate)
            {
                foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())Pending.Remove(k);
                if(Pending.Values.Any(x=>x.Seller==s.Seller||x.Seller==s.Buyer||x.Buyer==s.Seller||x.Buyer==s.Buyer))return null;
                var intent=new VehicleSaleIntent(s,seller,buyer,car,epoch,now);
                Pending.Add(s.Buyer,intent);return intent;
            }
        }
        public bool HasPending(int uuid,DateTime now)
        {
            lock(Gate)return Pending.Values.Any(i=>(i.Buyer==uuid||i.Seller==uuid)&&i.Expires>now);
        }
        public VehicleSaleIntent Take(int uuid,Guid token,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Token!=token)return null;
                Pending.Remove(uuid);return now<intent.Expires?intent:null;
            }
        }
    }
    public static class VehicleSaleStore
    {
        internal static bool ValidQuote(VehicleSaleSnapshot s)=>s!=null&&s.Seller>0&&s.Buyer>0&&s.Seller!=s.Buyer&&s.Price>0&&s.Price<=100000000&&
            !string.IsNullOrWhiteSpace(s.SellerName)&&!string.IsNullOrWhiteSpace(s.BuyerName)&&s.SellerName!=s.BuyerName&&
            !string.IsNullOrWhiteSpace(s.SellerLogin)&&!string.IsNullOrWhiteSpace(s.BuyerLogin)&&!string.Equals(s.SellerLogin,s.BuyerLogin,StringComparison.OrdinalIgnoreCase)&&
            s.Vehicle!=null&&s.Vehicle.Id>0&&s.Vehicle.Owner==s.SellerName&&s.Vehicle.KeyNum>=0&&s.Vehicle.KeyNum<int.MaxValue&&
            !string.IsNullOrWhiteSpace(s.Vehicle.Model)&&PurchaseStore.CanonicalPlate(s.Vehicle.Number)!=null;

        private static bool SameGarage(AdminClearGarageSnapshot a,AdminClearGarageSnapshot b)=>a!=null&&b!=null&&
            a.Id==b.Id&&a.BaseType==b.BaseType&&a.Upgrade==b.Upgrade&&a.Slots==b.Slots;

        public static VehicleSaleResult Buy(ServerBD db,VehicleSaleSnapshot s,int buyerCash,int sellerCash,IEnumerable<int> reserved,Func<string,bool> isAir,Guid token,Func<ServerBD,int,int,string,int,bool> capture)
        {
            if(token==Guid.Empty||capture==null||!ValidQuote(s)||s.MaxCars<=0||s.MaxCars>38||isAir==null||s.BuyerHouses==null||s.BuyerHouses.Any(string.IsNullOrWhiteSpace)||s.BuyerHouses.Distinct().Count()!=s.BuyerHouses.Length||
                s.ReferencedGarages==null||s.ReferencedGarages.Any(g=>g==null)||
                s.ReferencedGarages.Select(g=>g.Id).Distinct().Count()!=s.ReferencedGarages.Length||
                !TradeStore.TryCash(buyerCash,sellerCash,s.Price,0,out int nextBuyer,out int nextSeller))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(var who in new[]{(s.Seller,s.SellerLogin),(s.Buyer,s.BuyerLogin)}.OrderBy(x=>x.Item2,StringComparer.Ordinal))
            {
                var account=db.Accounts.Where(a=>a.Login==who.Item2);
                if(account.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
                var row=account.Single();
                if(!string.Equals(row.Login,who.Item2,StringComparison.OrdinalIgnoreCase)||!PropertySaleRules.AccountOwns(row,who.Item1))return null;
            }
            foreach(var who in new[]{(s.Seller,s.SellerName,sellerCash),(s.Buyer,s.BuyerName,buyerCash)}.OrderBy(x=>x.Item1))
            {
                var character=db.Characters.Where(c=>c.Uuid==who.Item1&&!c.IsDelete&&c.Money==who.Item3);
                if(character.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
                var row=character.Single();if(row.Firstname+"_"+row.Lastname!=who.Item2)return null;
            }
            if(db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Seller||r.Second==s.Seller||r.First==s.Buyer||r.Second==s.Buyer)))return null;
            var vehicle=db.Vehicles.Where(v=>v.AutoId==s.Vehicle.Id);
            if(vehicle.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!AdminClearVehicleStore.Same(vehicle.Single(),s.Vehicle)||
                db.Auctions.Any(a=>a.Type==2&&a.ElementId==s.Vehicle.Id&&!a.IsEnd)||
                db.Vehicleticket.Any(t=>t.Type==0&&t.VehAutoId==s.Vehicle.Id&&t.IsEvac))return null;
            string plate=PurchaseStore.CanonicalPlate(s.Vehicle.Number);
            if(!PurchaseStore.AcquirePlateMutex(db,plate)||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||db.Execute<int>("SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||AdminClearVehicleStore.PendingGarageSlot(db,s.Vehicle.Id)||db.Execute<int>("SELECT COUNT(*) FROM vehicle_tuning_receipts WHERE published=0 AND UPPER(TRIM(plate))=@plate",new LinqToDB.Data.DataParameter("plate",plate))!=0||PurchaseStore.CountPlateVehicles(db,plate)!=1||PurchaseStore.CountPlateItems(db,plate)!=0)return null;
            var homes=db.Houses.Where(h=>h.Owner==s.BuyerName).ToList();
            if(!homes.Select(h=>h.Id).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(s.BuyerHouses.OrderBy(x=>x,StringComparer.Ordinal)))return null;
            foreach(string homeId in s.BuyerHouses.OrderBy(x=>x,StringComparer.Ordinal))
                if(db.Houses.Where(h=>h.Id==homeId&&h.Owner==s.BuyerName).Set(h=>h.Owner,h=>h.Owner).Update()!=1)return null;
            if(s.BuyerHouse==null)
            {
                if(homes.Count!=0||s.BuyerGarage!=null||s.MaxCars!=38)return null;
            }
            else
            {
                var chosen=homes.SingleOrDefault(h=>h.Id==s.BuyerHouse);
                if(chosen==null||s.BuyerGarage==null||chosen.Garage!=s.BuyerGarage.Id||
                    db.Houses.Count(h=>h.Garage==s.BuyerGarage.Id)!=1||
                    !int.TryParse(s.BuyerHouse,out int houseId)||db.Auctions.Any(a=>!a.IsEnd&&a.Type==0&&a.ElementId==houseId))return null;
                var home=db.Houses.Where(h=>h.Id==s.BuyerHouse&&h.Owner==s.BuyerName&&h.Garage==s.BuyerGarage.Id);
                if(home.Set(h=>h.Owner,h=>h.Owner).Update()!=1)return null;
            }
            if(db.Vehicles.Where(v=>v.Holder==s.BuyerName||v.Holder==s.BuyerName+"_Auction").Select(v=>v.Model).ToList().Count(m=>!isAir(m))>=s.MaxCars)return null;
            var actual=AdminClearVehicleStore.ReadExternalGarages(db,new[]{s.Vehicle},Array.Empty<AdminClearHouseSnapshot>());
            if(actual==null||actual.Length!=s.ReferencedGarages.Length||
                !actual.Zip(s.ReferencedGarages.OrderBy(g=>g.Id),SameGarage).All(x=>x))return null;
            var all=actual.ToDictionary(g=>g.Id);
            if(s.BuyerGarage!=null)
            {
                if(all.TryGetValue(s.BuyerGarage.Id,out var prior)&&!SameGarage(prior,s.BuyerGarage))return null;
                all[s.BuyerGarage.Id]=s.BuyerGarage;
            }
            var slots=new Dictionary<int,Dictionary<int,int>>();
            foreach(var saved in all.Values.OrderBy(x=>x.Id))
            {
                var query=db.Garages.Where(g=>g.Id==saved.Id);
                if(query.Set(g=>g.CarSlots,g=>g.CarSlots).Update()!=1)return null;
                var row=query.Single();
                if(row.Type!=saved.BaseType||row.Upgraded!=saved.Upgrade||row.CarSlots!=saved.Slots)return null;
                var parsed=AdminClearVehicleStore.ParseSlots(row.CarSlots);if(parsed==null)return null;
                slots[saved.Id]=parsed.Where(x=>x.Value!=s.Vehicle.Id).ToDictionary(x=>x.Key,x=>x.Value);
            }
            if(s.BuyerGarage!=null&&!isAir(s.Vehicle.Model))
            {
                int type=s.BuyerGarage.Upgrade!=-1?s.BuyerGarage.Upgrade:s.BuyerGarage.BaseType;
                if(type!=-1&&type!=6)
                {
                    var dest=slots[s.BuyerGarage.Id];
                    int free=Enumerable.Range(0,s.MaxCars).Where(i=>!dest.ContainsKey(i)).DefaultIfEmpty(-1).First();
                    if(free<0)return null;
                    dest[free]=s.Vehicle.Id;
                }
            }
            if(AdminClearInventoryStore.ReadVehicleScope(db,s.Vehicle)==null)return null;
            int keynum=s.Vehicle.KeyNum+1;string data=$"{s.Vehicle.Id}_{keynum}";
            if(db.ItemsData.Any(i=>i.ItemId==19&&i.ItemData==data))return null;
            var key=WarehouseStore.Insert(db,s.Buyer,19,1,data,reserved);if(key==null)return null;
            foreach(var garage in slots)
                if(db.Garages.Where(g=>g.Id==garage.Key).Set(g=>g.CarSlots,AdminClearVehicleStore.SerializeSlots(garage.Value)).Update()!=1)
                    throw new InvalidOperationException("Vehicle sale garage changed.");
            if(vehicle.Set(v=>v.Holder,s.BuyerName).Set(v=>v.Keynum,keynum).Set(v=>v.Position,"").Set(v=>v.Rotation,"").Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Buyer&&c.Money==buyerCash).Set(c=>c.Money,nextBuyer).Update()!=1||
                db.Characters.Where(c=>c.Uuid==s.Seller&&c.Money==sellerCash).Set(c=>c.Money,nextSeller).Update()!=1)
                throw new InvalidOperationException("Vehicle sale source changed.");
            // The one-use runtime intent ID binds both gross movements to the same
            // transaction as the wallet, key, garage and ownership updates.
            if(!capture(db,s.Buyer,s.Seller,token.ToString("N"),s.Price))
                throw new InvalidOperationException("Vehicle sale finance capture failed.");
            tx.Commit();return new VehicleSaleResult{Key=key,KeyNum=keynum,Garages=slots};
        }
    }
}
