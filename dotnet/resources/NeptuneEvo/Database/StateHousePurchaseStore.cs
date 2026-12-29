using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class StateHouseQuote
    {
        public int Actor,HouseId,Type,Price,BankId,GarageId,AdminLevel,Reserve;
        public double Rate;
        public long Epoch;
        public string Login,Name;
        internal StateHouseQuote Copy()=>(StateHouseQuote)MemberwiseClone();
    }
    public sealed class StateHouseIntent
    {
        private readonly StateHouseQuote quote;
        private readonly object player,account,character,session,house,shape,garage;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public StateHouseQuote Quote=>quote.Copy();
        internal StateHouseIntent(StateHouseQuote q,object p,object a,object c,object s,object h,object x,object g,DateTime now)
        {quote=q.Copy();player=p;account=a;character=c;session=s;house=h;shape=x;garage=g;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(StateHouseQuote q,object p,object a,object c,object s,object h,object x,object g,DateTime now)=>
            now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(house,h)&&ReferenceEquals(shape,x)&&ReferenceEquals(garage,g)&&StateHousePurchaseStore.Same(quote,q);
    }
    public sealed class StateHouseIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,StateHouseIntent> entries=new Dictionary<int,StateHouseIntent>();
        public StateHouseIntent Issue(StateHouseQuote q,object p,object a,object c,object s,object h,object x,object g,DateTime now)
        {
            if(!StateHousePurchaseStore.Valid(q)||p==null||a==null||c==null||s==null||h==null||x==null||g==null)return null;
            lock(gate){foreach(var k in entries.Where(e=>e.Value.Expires<=now).Select(e=>e.Key).ToArray())entries.Remove(k);var i=new StateHouseIntent(q,p,a,c,s,h,x,g,now);entries[q.Actor]=i;return i;}
        }
        public StateHouseIntent Take(int actor,Guid token,object p,object a,object c,object s,DateTime now)
        {lock(gate){if(!entries.TryGetValue(actor,out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;entries.Remove(actor);return now<i.Expires?i:null;}}
        public void Cancel(int actor,object p,object a,object c,object s,Guid? token=null)
        {lock(gate)if(entries.TryGetValue(actor,out var i)&&i.Actor(p,a,c,s)&&(!token.HasValue||i.Token==token))entries.Remove(actor);}
    }
    public sealed class StateHouseResidence
    {
        public int HouseId,GarageId;
        public string Owner,Roommates;
    }
    public sealed class StateHouseCarPlan
    {
        public int Id;
        public bool Ticketed,AlreadyPersonal,NormalizePosition;
    }
    public sealed class StateHouseGaragePlan
    {
        public Dictionary<int,int> Slots;
        public int[] Spawn,Normalize;
    }
    public sealed class StateHousePurchaseSnapshot
    {
        public StateHouseQuote Quote;
        public int Cash,ReserveBefore;
        public int? DbHotel,DbHotelLeft;
        public sbyte Locked,Alarm;
        public sbyte? Healkit;
        public string HousePosition,Roommates,BankHolder;
        public AdminClearGarageSnapshot TargetGarage,PriorGarage;
        public StateHouseResidence PriorResidence;
        public HouseSaleCar[] BuyerCars,OldTargetCars;
        public int[] MissingTargetCars;
        public StateHouseCarPlan[] CarOrder;
    }
    public static partial class StateHousePurchaseStore
    {
        public static bool TryPrice(int price,int cash,int adminLevel,out int next)
        {
            next=0;if(price<0||cash<0||price>cash||price==0&&adminLevel<=5)return false;
            next=cash-price;return true;
        }
        public static bool TryReserve(int price,double rate,out int reserve)
        {
            reserve=0;if(price<0||double.IsNaN(rate)||double.IsInfinity(rate)||rate<0)return false;
            double tax=price/100f*rate;
            if(double.IsInfinity(tax)||tax>int.MaxValue/2d)return false;
            long value=2L*Convert.ToInt32(tax);if(value>int.MaxValue)return false;reserve=(int)value;return true;
        }
        public static bool Valid(StateHouseQuote q)=>q!=null&&q.Actor>0&&q.HouseId>=0&&q.Type>=0&&q.Type<=9&&q.BankId>0&&q.GarageId>0&&q.Epoch>=0&&
            !string.IsNullOrWhiteSpace(q.Login)&&q.Login.Length<=50&&!string.IsNullOrWhiteSpace(q.Name)&&q.Name.Length<=50&&TryPrice(q.Price,int.MaxValue,q.AdminLevel,out _)&&
            TryReserve(q.Price,q.Rate,out int reserve)&&q.Reserve==reserve;
        public static bool Same(StateHouseQuote a,StateHouseQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.HouseId==b.HouseId&&a.Type==b.Type&&a.Price==b.Price&&
            a.BankId==b.BankId&&a.GarageId==b.GarageId&&a.AdminLevel==b.AdminLevel&&a.Reserve==b.Reserve&&a.Rate==b.Rate&&a.Epoch==b.Epoch&&a.Login==b.Login&&a.Name==b.Name;
        public static Dictionary<string,JsonElement> ParseRoommates(string raw)
        {
            if(raw==null)return null;
            try
            {
                using var doc=JsonDocument.Parse(raw);if(doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
                var result=new Dictionary<string,JsonElement>(StringComparer.Ordinal);var canonical=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var p in doc.RootElement.EnumerateObject())
                    if(string.IsNullOrWhiteSpace(p.Name)||p.Value.ValueKind!=JsonValueKind.Object||!canonical.Add(p.Name)||!result.TryAdd(p.Name,p.Value.Clone()))return null;
                return result;
            }
            catch(JsonException){return null;}
        }
        public static string RemoveResident(string raw,string name)
        {var residents=ParseRoommates(raw);if(residents==null||!residents.Remove(name))return null;return JsonSerializer.Serialize(residents);}
        private static bool ValidCars(HouseSaleCar[] cars)=>cars!=null&&cars.All(c=>c!=null&&c.Id>0&&!string.IsNullOrWhiteSpace(c.Owner)&&!string.IsNullOrWhiteSpace(c.Model)&&
            PurchaseStore.CanonicalPlate(c.Number)!=null&&c.KeyNum>=0)&&cars.Select(c=>c.Id).Distinct().Count()==cars.Length;
        // Preserve the old SpawnCars policy: no total-car eligibility cap for a state house.
        // Keep exact retained buyer slots, fill only available slots, skip existing personal
        // handles and impounded cars, and try only the first ground car at outdoor parking.
        public static StateHouseGaragePlan PlanGarage(AdminClearGarageSnapshot target,HouseSaleCar[] cars,StateHouseCarPlan[] order,Func<string,bool> isAir)
        {
            if(target==null||target.Id<=0||!ValidCars(cars)||order==null||order.Any(x=>x==null)||isAir==null)return null;
            int type=target.Upgrade==-1?target.BaseType:target.Upgrade,capacity=HouseSaleStore.Capacity(type);
            if(capacity<=0||HouseSaleStore.Capacity(target.BaseType)<=0)return null;
            var old=AdminClearVehicleStore.ParseSlots(target.Slots);if(old==null||old.Keys.Any(k=>k<0||k>=capacity)||old.Values.Distinct().Count()!=old.Count)return null;
            var ground=cars.Where(c=>!isAir(c.Model)).ToDictionary(c=>c.Id);
            if(order.Length!=ground.Count||!order.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(ground.Keys.OrderBy(x=>x)))return null;
            bool outside=type==-1||type==6;
            if(order.Any(p=>p.NormalizePosition&&(outside||p.AlreadyPersonal||p.Ticketed||string.IsNullOrEmpty(ground[p.Id].Position))))return null;
            var slots=old.Where(x=>ground.ContainsKey(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
            var spawn=new List<int>();var normalize=new List<int>();
            foreach(var p in order)
            {
                var car=ground[p.Id];
                if(!p.Ticketed&&!p.AlreadyPersonal)
                {
                    bool needsSlot=!outside||!string.IsNullOrEmpty(car.Position);
                    if(!needsSlot||slots.Values.Contains(p.Id)||slots.Count<capacity)
                    {
                        if(needsSlot&&!slots.Values.Contains(p.Id))slots.Add(Enumerable.Range(0,capacity).First(k=>!slots.ContainsKey(k)),p.Id);
                        spawn.Add(p.Id);if(p.NormalizePosition)normalize.Add(p.Id);
                    }
                }
                if(outside)break;
            }
            return new StateHouseGaragePlan{Slots=slots,Spawn=spawn.ToArray(),Normalize=normalize.ToArray()};
        }
    }
}
