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
    public sealed class HouseSaleCar
    {
        public int Id,KeyNum;
        public string Owner,Number,Model,Position,Rotation;
    }
    public sealed class HouseSaleSnapshot : PropertyDealQuote
    {
        public int BankId,Balance;
        public sbyte Locked,Alarm;
        public sbyte? Healkit;
        public string BankHolder,Roommates,Furniture,FurnitureData,FurnitureAccess;
        public bool FurniturePresent;
        public AdminClearGarageSnapshot Garage;
        public HouseSaleCar[] BuyerCars,OldSlotCars;
        public AdminClearGarageSnapshot[] ExternalGarages;
    }
    public sealed class HouseSaleResult
    {
        public Dictionary<int,Dictionary<int,int>> Garages;
    }
    public static class HouseSaleStore
    {
        public static bool ValidPrice(int type,int market,int price)=>type>=0&&type<=9&&market>0&&price>0&&price>=market/2&&(type>2||(long)price<=(long)market*3);
        public static int MinimumReserve(int market)=>market<=0?int.MaxValue:checked(2*Convert.ToInt32(market/100*0.026));
        public static int Capacity(int type)=>type switch {-1=>1,0=>2,1=>3,2=>4,3=>5,4=>6,5=>10,6=>1,7=>15,8=>23,9=>38,_=>0};
        private static HashSet<string> Residents(string raw)
        {
            if(raw==null)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
                var parking=new HashSet<string>(StringComparer.Ordinal);
                var canonical=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var p in doc.RootElement.EnumerateObject())
                {
                    if(string.IsNullOrWhiteSpace(p.Name)||p.Value.ValueKind!=JsonValueKind.Object||!canonical.Add(p.Name))return null;
                    var flags=p.Value.EnumerateObject().Where(v=>string.Equals(v.Name,"isPark",StringComparison.OrdinalIgnoreCase)).ToArray();
                    if(flags.Length>1||flags.Length==1&&(flags[0].Name!="isPark"||
                        flags[0].Value.ValueKind!=JsonValueKind.True&&flags[0].Value.ValueKind!=JsonValueKind.False))return null;
                    if(flags.Length==1&&flags[0].Value.ValueKind==JsonValueKind.True)parking.Add(p.Name);
                }
                return parking;
            }
            catch(JsonException){return null;}
        }
        private static HouseSaleCar Car(Vehicles v)=>new HouseSaleCar{Id=v.AutoId,Owner=v.Holder,Number=v.Number,Model=v.Model,KeyNum=v.Keynum,Position=v.Position,Rotation=v.Rotation};
        private static bool Same(HouseSaleCar a,HouseSaleCar b)=>a!=null&&b!=null&&a.Id==b.Id&&a.Owner==b.Owner&&a.Number==b.Number&&a.Model==b.Model&&a.KeyNum==b.KeyNum&&a.Position==b.Position&&a.Rotation==b.Rotation;
        private static bool SameGarage(AdminClearGarageSnapshot a,AdminClearGarageSnapshot b)=>a!=null&&b!=null&&a.Id==b.Id&&a.BaseType==b.BaseType&&a.Upgrade==b.Upgrade&&a.Slots==b.Slots;
        private static bool ExactCars(HouseSaleCar[] a,HouseSaleCar[] b)=>a!=null&&b!=null&&a.Length==b.Length&&a.Zip(b.OrderBy(c=>c.Id),Same).All(x=>x);
        public static HouseSaleCar[] ReadBuyerCars(ServerBD db,string buyer)
        {
            if(string.IsNullOrWhiteSpace(buyer)||db.Vehicles.Any(v=>v.Holder==buyer+"_Auction"))return null;
            var rows=db.Vehicles.Where(v=>v.Holder==buyer).ToList();
            if(rows.Any(v=>v.Holder!=buyer))return null;
            return rows.Select(Car).OrderBy(v=>v.Id).ToArray();
        }
        public static HouseSaleCar[] ReadSlotCars(ServerBD db,string raw)
        {
            var slots=AdminClearVehicleStore.ParseSlots(raw);if(slots==null||slots.Values.Distinct().Count()!=slots.Count)return null;
            var result=new List<HouseSaleCar>();
            foreach(int id in slots.Values.OrderBy(x=>x))
            {
                var row=db.Vehicles.SingleOrDefault(v=>v.AutoId==id);if(row==null)return null;result.Add(Car(row));
            }
            return result.ToArray();
        }
        public static AdminClearGarageSnapshot[] ReadBuyerGarages(ServerBD db,HouseSaleCar[] cars,int target)
        {
            if(cars==null||cars.Any(c=>c==null))return null;
            var result=AdminClearVehicleStore.ReadExternalGarages(db,cars.Select(c=>new AdminClearVehicleSnapshot{Id=c.Id}).ToArray(),Array.Empty<AdminClearHouseSnapshot>());
            return result?.Where(g=>g.Id!=target).ToArray();
        }
        private static bool ValidCars(HouseSaleCar[] cars)=>cars!=null&&cars.All(c=>c!=null&&c.Id>0&&!string.IsNullOrWhiteSpace(c.Owner)&&!string.IsNullOrWhiteSpace(c.Model)&&PurchaseStore.CanonicalPlate(c.Number)!=null&&c.KeyNum>=0)&&cars.Select(c=>c.Id).Distinct().Count()==cars.Length;
        public static HouseSaleResult Buy(ServerBD db,HouseSaleSnapshot s,int buyerCash,int sellerCash,Func<string,bool> isAir,Func<ServerBD,int,int,string,int,bool> capture=null)
        {
            if(!BusinessSaleStore.ValidParties(s)||!ValidPrice(s.Type,s.MarketPrice,s.Price)||s.BuyerVip<0||s.BuyerVip>5||s.Operation==Guid.Empty||
                s.BankId<=0||s.Balance<MinimumReserve(s.MarketPrice)||s.BankHolder==null||s.Garage==null||s.Garage.Id<=0||
                s.Locked<0||s.Locked>1||s.Alarm<0||s.Alarm>1||(s.Healkit.HasValue&&(s.Healkit<0||s.Healkit>1))||
                !ValidCars(s.BuyerCars)||!ValidCars(s.OldSlotCars)||s.ExternalGarages==null||s.ExternalGarages.Any(g=>g==null||g.Id<=0||g.Id==s.Garage.Id)||
                s.ExternalGarages.Select(g=>g.Id).Distinct().Count()!=s.ExternalGarages.Length||isAir==null||
                !TradeStore.TryCash(buyerCash,sellerCash,s.Price,0,out int nextBuyer,out int nextSeller))return null;
            var residents=Residents(s.Roommates);if(residents==null)return null;
            int baseCap=Capacity(s.Garage.BaseType),type=s.Garage.Upgrade==-1?s.Garage.BaseType:s.Garage.Upgrade,cap=Capacity(type);
            if(baseCap<=0||cap<=0||s.BuyerCars.Any(c=>c.Owner!=s.BuyerName)||s.BuyerCars.Count(c=>!isAir(c.Model))>baseCap)return null;
            var oldSlots=AdminClearVehicleStore.ParseSlots(s.Garage.Slots);
            if(oldSlots==null||oldSlots.Keys.Any(k=>k>=cap)||oldSlots.Values.Distinct().Count()!=oldSlots.Count||
                !oldSlots.Values.OrderBy(x=>x).SequenceEqual(s.OldSlotCars.Select(c=>c.Id).OrderBy(x=>x))||
                s.OldSlotCars.Any(c=>c.Owner!=s.SellerName&&!residents.Contains(c.Owner)||isAir(c.Model)))return null;
            var parked=s.BuyerCars.Where(c=>!isAir(c.Model)&&string.IsNullOrEmpty(c.Position)).OrderBy(c=>c.Id).ToArray();
            if(parked.Length>cap)return null;
            string id=s.Id.ToString(CultureInfo.InvariantCulture),token=s.Operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(var who in new[]{(s.Seller,s.SellerLogin),(s.Buyer,s.BuyerLogin)}.OrderBy(x=>x.Item2,StringComparer.Ordinal))
            {
                var q=db.Accounts.Where(a=>a.Login==who.Item2);if(q.Set(a=>a.Redbucks,a=>a.Redbucks).Update()!=1)return null;
                var row=q.Single();if(!string.Equals(row.Login,who.Item2,StringComparison.OrdinalIgnoreCase)||!PropertySaleRules.AccountOwns(row,who.Item1)||who.Item1==s.Buyer&&row.Viplvl!=s.BuyerVip)return null;
            }
            foreach(var who in new[]{(s.Seller,s.SellerName,sellerCash),(s.Buyer,s.BuyerName,buyerCash)}.OrderBy(x=>x.Item1))
            {
                var q=db.Characters.Where(c=>c.Uuid==who.Item1&&!c.IsDelete&&c.Money==who.Item3);if(q.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
                var row=q.Single();if(row.Firstname+"_"+row.Lastname!=who.Item2||row.Demorgan>0)return null;
            }
            if(db.Execute<int>("SELECT COUNT(*) FROM house_invite_receipts WHERE published=0 AND (owner_id=@buyer OR guest_id=@buyer OR owner_id=@seller OR guest_id=@seller)",new DataParameter("buyer",s.Buyer),new DataParameter("seller",s.Seller))!=0||db.GetTable<PropertySaleReceipt>().Any(r=>r.Token==token)||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==s.Seller||r.Second==s.Seller||r.First==s.Buyer||r.Second==s.Buyer))||
                db.Houses.Any(h=>h.Owner==s.BuyerName)||db.Auctions.Any(a=>a.Type==0&&!a.IsEnd&&(a.ElementId==s.Id||a.CreateUUID==s.Buyer||a.LastBetUUID==s.Buyer)))return null;
            var house=db.Houses.Where(h=>h.Id==id&&h.Owner==s.SellerName&&h.Type==s.Type&&h.Price==s.MarketPrice&&h.Bank==s.BankId&&h.Garage==s.Garage.Id);
            if(house.Set(h=>h.Owner,h=>h.Owner).Update()!=1||db.Execute<int>("SELECT (SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM house_invite_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM house_upgrade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM furniture_trade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND destination=2 AND house_id=@house)",new DataParameter("house",s.Id))!=0)return null;
            var persisted=house.Single();if(persisted.Owner!=s.SellerName||persisted.Roommates!=s.Roommates||persisted.Locked!=s.Locked||persisted.Healkit!=s.Healkit||persisted.Alarm!=s.Alarm||
                db.Houses.Any(h=>h.Id!=id&&(h.Garage==s.Garage.Id||h.Bank==s.BankId))||db.Businesses.Any(b=>b.Money==s.BankId)||db.Characters.Any(c=>c.Bank==s.BankId))return null;
            if(!ExactCars(ReadBuyerCars(db,s.BuyerName),s.BuyerCars)||!ExactCars(ReadSlotCars(db,s.Garage.Slots),s.OldSlotCars))return null;
            foreach(var group in s.BuyerCars.Concat(s.OldSlotCars).GroupBy(c=>c.Id).OrderBy(g=>g.Key))
            {
                var expected=group.First();if(group.Any(c=>!Same(c,expected)))return null;
                var q=db.Vehicles.Where(v=>v.AutoId==expected.Id);if(q.Set(v=>v.Holder,v=>v.Holder).Update()!=1||!Same(Car(q.Single()),expected)||AdminClearVehicleStore.PendingGarageSlot(db,expected.Id)||db.Auctions.Any(a=>a.Type==2&&a.ElementId==expected.Id&&!a.IsEnd))return null;
            }
            var referenced=ReadBuyerGarages(db,s.BuyerCars,s.Garage.Id);
            if(referenced==null||referenced.Length!=s.ExternalGarages.Length||!referenced.Zip(s.ExternalGarages.OrderBy(g=>g.Id),SameGarage).All(x=>x))return null;
            var output=new Dictionary<int,Dictionary<int,int>>();var ids=s.BuyerCars.Select(c=>c.Id).ToHashSet();
            foreach(var snapshot in s.ExternalGarages.Append(s.Garage).OrderBy(g=>g.Id))
            {
                var q=db.Garages.Where(g=>g.Id==snapshot.Id);if(q.Set(g=>g.CarSlots,g=>g.CarSlots).Update()!=1)return null;
                var row=q.Single();if(row.Type!=snapshot.BaseType||row.Upgraded!=snapshot.Upgrade||row.CarSlots!=snapshot.Slots)return null;
                var parsed=AdminClearVehicleStore.ParseSlots(row.CarSlots);if(parsed==null)return null;
                output[snapshot.Id]=snapshot.Id==s.Garage.Id
                    ?(type==-1||type==6?new Dictionary<int,int>():parked.Select((c,i)=>(c,i)).ToDictionary(x=>x.i,x=>x.c.Id))
                    :parsed.Where(x=>!ids.Contains(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
            }
            var bank=db.Money.Where(m=>m.Id==s.BankId&&m.Type==2&&m.Holder==s.BankHolder&&m.Balance==s.Balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return null;
            var furniture=db.Furniture.Where(f=>f.Uuid==s.Id);
            if(s.FurniturePresent)
            {
                if(furniture.Set(f=>f.Uuid,f=>f.Uuid).Update()!=1)return null;
                var row=furniture.Single();if(row.Furniture!=s.Furniture||row.Data!=s.FurnitureData||row.Access!=s.FurnitureAccess)return null;
            }
            else if(furniture.Any())return null;
            if(db.Insert(new PropertySaleReceipt{Token=token,Kind=(sbyte)PropertyDealKind.House,AssetId=s.Id,Seller=s.Seller,Buyer=s.Buyer,Price=s.Price,Created=DateTime.UtcNow})!=1||
                house.Set(h=>h.Owner,s.BuyerName).Set(h=>h.Roommates,"{}").Update()!=1)throw new InvalidOperationException("House sale source changed.");
            foreach(var g in output)
                if(db.Garages.Where(row=>row.Id==g.Key).Set(row=>row.CarSlots,AdminClearVehicleStore.SerializeSlots(g.Value)).Update()!=1)throw new InvalidOperationException("House sale garage changed.");
            if(db.Characters.Where(c=>c.Uuid==s.Buyer&&c.Money==buyerCash).Set(c=>c.Money,nextBuyer).Update()!=1||db.Characters.Where(c=>c.Uuid==s.Seller&&c.Money==sellerCash).Set(c=>c.Money,nextSeller).Update()!=1)
                throw new InvalidOperationException("House sale wallet changed.");
            // Gross asset movement, not job income; both entries must commit with the receipt.
            if(capture!=null&&!capture(db,s.Buyer,s.Seller,token,s.Price))
                throw new InvalidOperationException("House sale finance capture failed.");
            tx.Commit();return new HouseSaleResult{Garages=output};
        }
    }
}
