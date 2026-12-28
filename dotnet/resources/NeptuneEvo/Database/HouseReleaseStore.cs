using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class HouseReleaseSnapshot
    {
        public int Id,Uuid,Type,Price,BankId,Balance,GarageId,GarageBaseType,GarageUpgrade,Tax,Vip;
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
            if(s==null||operation==Guid.Empty||s.Id<0||s.Uuid<=0||s.Type<0||s.Price<=0||s.BankId<=0||
                string.IsNullOrWhiteSpace(s.Login)||string.IsNullOrWhiteSpace(s.Owner)||s.BankHolder==null||
                s.Balance<0||s.Tax<=s.Balance||s.GarageId<0||!ValidObject(s.Roommates)||
                s.GarageId>0&&!ValidObject(s.GarageSlots)||double.IsNaN(s.Rate)||double.IsInfinity(s.Rate)||s.Rate<0||
                s.Price/100f*s.Rate>int.MaxValue||Convert.ToInt32(s.Price/100f*s.Rate)!=s.Tax)return null;
            int amount=Compensation(s.Price,s.Vip,s.Online);
            if(amount<=0)return null;
            string id=s.Id.ToString(CultureInfo.InvariantCulture),source=$"house-release:{id}:{operation:D}";
            using var tx=db.BeginTransaction();
            var accountQuery=db.Accounts.Where(a=>a.Login==s.Login);
            if(accountQuery.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1)return null;
            var account=accountQuery.Single();
            if(!AccountOwns(account,s.Uuid)||s.Online&&account.Viplvl!=s.Vip)return null;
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
            var payout=PayoutStore.Enqueue(db,source,s.Uuid,amount,false,s.Type==7?"parking tax foreclosure":"house tax foreclosure");
            if(payout==null||payout.Settled)throw new InvalidOperationException("Home payout receipt failed.");
            tx.Commit();
            return new HouseReleaseResult{Payout=payout,CollectedTax=s.Balance};
        }
    }
}
