using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public enum HouseReleaseMode { TaxForeclosure, GovernmentSale, AdminRevoke }
    public sealed class HouseSaleIntent
    {
        public Guid Token {get;}
        public int Uuid {get;}
        public string Owner {get;}
        public int HouseId {get;}
        public int Type {get;}
        public int Price {get;}
        public int Vip {get;}
        public int Amount {get;}
        public long OwnershipEpoch {get;}
        public DateTime Expires {get;}
        internal HouseSaleIntent(int uuid,string owner,int houseId,int type,int price,int vip,long epoch,int amount,DateTime expires)
        {
            Token=Guid.NewGuid();Uuid=uuid;Owner=owner;HouseId=houseId;Type=type;Price=price;Vip=vip;
            OwnershipEpoch=epoch;Amount=amount;Expires=expires;
        }
        public bool Matches(int uuid,string owner,int houseId,int type,int price,int vip,long epoch,DateTime now)=>
            now<Expires&&uuid==Uuid&&owner==Owner&&houseId==HouseId&&type==Type&&price==Price&&vip==Vip&&epoch==OwnershipEpoch;
    }
    public sealed class HouseSaleIntentStore
    {
        private readonly object Gate=new object();
        private readonly Dictionary<int,HouseSaleIntent> Pending=new Dictionary<int,HouseSaleIntent>();
        public HouseSaleIntent Issue(int uuid,string owner,int id,int type,int price,int vip,long epoch,DateTime now)
        {
            int amount=HouseReleaseStore.SaleCompensation(price,vip);
            if(uuid<=0||string.IsNullOrWhiteSpace(owner)||id<0||type<0||amount<=0)return null;
            lock(Gate)
            {
                foreach(var key in Pending.Where(p=>p.Value.Expires<=now).Select(p=>p.Key).ToList())Pending.Remove(key);
                var intent=new HouseSaleIntent(uuid,owner,id,type,price,vip,epoch,amount,now.AddMinutes(2));
                Pending[uuid]=intent;return intent;
            }
        }
        // Only the exact token may consume an intent, including cancellation.
        public HouseSaleIntent Take(int uuid,Guid token,DateTime now)
        {
            lock(Gate)
            {
                if(!Pending.TryGetValue(uuid,out var intent)||intent.Token!=token)return null;
                Pending.Remove(uuid);
                return now<intent.Expires?intent:null;
            }
        }
    }

    public sealed class HouseReleaseSnapshot
    {
        public int Id,Uuid,Type,Price,BankId,Balance,GarageId,GarageBaseType,GarageUpgrade,Tax,Vip,QuotedAmount;
        public HouseReleaseMode Mode;
        public string Owner,Login,BankHolder,Roommates,GarageSlots;
        public double Rate;
        public bool Online;
    }
    public sealed class HouseReleaseResult
    {
        public PayoutRow Payout {get;set;}
        public int CollectedTax {get;set;}
    }
    public static class HouseReleaseStore
    {
        // Preserve the established online VIP tariff and offline base rate.
        public static int Compensation(int price,int vip,bool online)
        {
            if(price<=0||online&&(vip<0||vip>5))return 0;
            double rate=online?new[]{0.6,0.65,0.7,0.75,0.8,0.8}[vip]:0.6;
            return Convert.ToInt32(price*rate);
        }
        public static int SaleCompensation(int price,int vip)
        {
            if(price<=0||vip<0||vip>5)return 0;
            return Convert.ToInt32(price*(vip<=2?0.4:vip==3?0.5:0.6));
        }
        public static bool AccountOwns(global::Database.Accounts account,int uuid)
        {
            if(account==null||uuid<=0)return false;
            if(account.Character1==uuid||account.Character2==uuid||account.Character3==uuid)return true;
            try{return JsonSerializer.Deserialize<int[]>(account.Characters)?.Contains(uuid)==true;}
            catch(JsonException){return false;}catch(ArgumentNullException){return false;}
        }
        private static bool ValidObject(string value)
        {
            if(value==null)return false;
            try
            {
                using var doc=JsonDocument.Parse(value);
                if(doc.RootElement.ValueKind!=JsonValueKind.Object)return false;
                var keys=new HashSet<string>(StringComparer.Ordinal);
                return doc.RootElement.EnumerateObject().All(p=>keys.Add(p.Name));
            }
            catch(JsonException){return false;}
        }
        public static HouseReleaseResult Release(ServerBD db,HouseReleaseSnapshot s,Guid operation)
        {
            if(s==null||operation==Guid.Empty||s.Id<0||s.Uuid<=0||s.Type<0||s.Price<0||s.BankId<=0||
                string.IsNullOrWhiteSpace(s.Login)||string.IsNullOrWhiteSpace(s.Owner)||s.BankHolder==null||
                s.Balance<0||s.GarageId<0||!ValidObject(s.Roommates)||s.GarageId>0&&!ValidObject(s.GarageSlots))return null;
            int amount;
            switch(s.Mode)
            {
                case HouseReleaseMode.TaxForeclosure:
                    if(s.QuotedAmount!=0||s.Tax<=s.Balance||double.IsNaN(s.Rate)||double.IsInfinity(s.Rate)||s.Rate<0||
                        s.Price/100f*s.Rate>int.MaxValue||Convert.ToInt32(s.Price/100f*s.Rate)!=s.Tax)return null;
                    amount=Compensation(s.Price,s.Vip,s.Online);
                    if(amount<=0)return null;
                    break;
                case HouseReleaseMode.GovernmentSale:
                    amount=SaleCompensation(s.Price,s.Vip);
                    if(!s.Online||s.Tax!=0||s.Rate!=0||amount<=0||amount!=s.QuotedAmount)return null;
                    break;
                case HouseReleaseMode.AdminRevoke:
                    if(s.Tax!=0||s.Rate!=0||s.QuotedAmount!=0)return null;
                    amount=0;
                    break;
                default:return null;
            }
            string id=s.Id.ToString(CultureInfo.InvariantCulture),source=$"house-release:{id}:{operation:D}";
            using var tx=db.BeginTransaction();
            var accountQuery=db.Accounts.Where(a=>a.Login==s.Login);
            if(accountQuery.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1)return null;
            var account=accountQuery.Single();
            if(!AccountOwns(account,s.Uuid)||s.Mode!=HouseReleaseMode.AdminRevoke&&s.Online&&account.Viplvl!=s.Vip)return null;
            var character=db.Characters.Where(c=>c.Uuid==s.Uuid&&!c.IsDelete);
            if(character.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            var c=character.Single();
            if(c.Firstname+"_"+c.Lastname!=s.Owner)return null;
            var house=db.Houses.Where(h=>h.Id==id&&h.Owner==s.Owner&&h.Type==s.Type&&h.Price==s.Price&&h.Bank==s.BankId&&h.Garage==s.GarageId);
            if(house.Set(h=>h.Owner,h=>h.Owner).Update()!=1)return null;
            var persisted=house.Single();
            if(persisted.Owner!=s.Owner||persisted.Roommates!=s.Roommates||db.Auctions.Any(a=>a.Type==0&&a.ElementId==s.Id&&!a.IsEnd))return null;
            if(db.Houses.Any(h=>h.Id!=id&&h.Bank==s.BankId)||db.Businesses.Any(b=>b.Money==s.BankId))return null;
            if(s.GarageId>0)
            {
                if(db.Houses.Any(h=>h.Id!=id&&h.Garage==s.GarageId))return null;
                var garage=db.Garages.Where(g=>g.Id==s.GarageId&&g.Type==s.GarageBaseType&&g.Upgraded==s.GarageUpgrade);
                if(garage.Set(g=>g.Upgraded,g=>g.Upgraded).Update()!=1||garage.Single().CarSlots!=s.GarageSlots)return null;
                if(garage.Set(g=>g.Upgraded,-1).Set(g=>g.CarSlots,"{}").Update()!=1)
                    throw new InvalidOperationException("Garage release failed.");
            }
            var bank=db.Money.Where(m=>m.Id==s.BankId&&m.Type==2&&m.Holder==s.BankHolder&&m.Balance==s.Balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return null;
            if(db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;
            if(house.Set(h=>h.Owner,"").Set(h=>h.Roommates,"{}").Set(h=>h.Healkit,(sbyte?)0).Set(h=>h.Alarm,(sbyte)0).Update()!=1||
                bank.Set(m=>m.Balance,0).Update()!=1)
                throw new InvalidOperationException("Home release failed.");
            PayoutRow payout=null;
            if(s.Mode!=HouseReleaseMode.AdminRevoke)
            {
                string detail=s.Mode==HouseReleaseMode.GovernmentSale
                    ?(s.Type==7?"government parking sale":"government house sale")
                    :(s.Type==7?"parking tax foreclosure":"house tax foreclosure");
                payout=PayoutStore.Enqueue(db,source,s.Uuid,amount,false,detail);
                if(payout==null||payout.Settled)throw new InvalidOperationException("Home payout receipt failed.");
            }
            tx.Commit();
            return new HouseReleaseResult{Payout=payout,CollectedTax=s.Mode==HouseReleaseMode.TaxForeclosure?s.Balance:0};
        }
    }
}
