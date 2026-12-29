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
    public enum HouseReleaseMode { TaxForeclosure, GovernmentSale, AdminRevoke }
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
        public static int SaleCompensation(int price,int vip)=>PropertySaleRules.Compensation(price,vip);
        public static bool AccountOwns(global::Database.Accounts account,int uuid)=>PropertySaleRules.AccountOwns(account,uuid);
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
        // Caller must already hold its source transaction and validate the
        // exact owner/account. Shared by paid, no-payout and bulk reset paths.
        internal static bool ResetAssetWithinTransaction(ServerBD db,HouseReleaseSnapshot s)
        {
            if(s==null||s.Id<0||s.Type<0||s.Price<0||s.BankId<=0||s.Balance<0||s.GarageId<0||
                string.IsNullOrWhiteSpace(s.Owner)||s.BankHolder==null||!ValidObject(s.Roommates)||
                s.GarageId>0&&!ValidObject(s.GarageSlots))return false;
            string id=s.Id.ToString(CultureInfo.InvariantCulture);
            var house=db.Houses.Where(h=>h.Id==id&&h.Owner==s.Owner&&h.Type==s.Type&&h.Price==s.Price&&h.Bank==s.BankId&&h.Garage==s.GarageId);
            if(house.Set(h=>h.Owner,h=>h.Owner).Update()!=1||db.Execute<int>("SELECT (SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM house_invite_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM house_upgrade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM garage_upgrade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM furniture_trade_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM furniture_craft_receipts WHERE published=0 AND house_id=@house)+(SELECT COUNT(*) FROM impound_receipts WHERE published=0 AND destination=2 AND house_id=@house)",new DataParameter("house",s.Id))!=0)return false;
            var persisted=house.Single();
            if(persisted.Owner!=s.Owner||persisted.Roommates!=s.Roommates||db.Auctions.Any(a=>a.Type==0&&a.ElementId==s.Id&&!a.IsEnd))return false;
            if(db.Houses.Any(h=>h.Id!=id&&h.Bank==s.BankId)||db.Businesses.Any(b=>b.Money==s.BankId)||db.Characters.Any(c=>c.Bank==s.BankId))return false;
            if(s.GarageId>0)
            {
                if(db.Houses.Any(h=>h.Id!=id&&h.Garage==s.GarageId))return false;
                var garage=db.Garages.Where(g=>g.Id==s.GarageId&&g.Type==s.GarageBaseType&&g.Upgraded==s.GarageUpgrade);
                if(garage.Set(g=>g.Upgraded,g=>g.Upgraded).Update()!=1||garage.Single().CarSlots!=s.GarageSlots)return false;
                if(garage.Set(g=>g.Upgraded,-1).Set(g=>g.CarSlots,"{}").Update()!=1)
                    throw new InvalidOperationException("Garage release failed.");
            }
            var bank=db.Money.Where(m=>m.Id==s.BankId&&m.Type==2&&m.Holder==s.BankHolder&&m.Balance==s.Balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return false;
            if(house.Set(h=>h.Owner,"").Set(h=>h.Roommates,"{}").Set(h=>h.Healkit,(sbyte?)0).Set(h=>h.Alarm,(sbyte)0).Update()!=1||
                bank.Set(m=>m.Balance,0).Update()!=1)
                throw new InvalidOperationException("Home release failed.");
            return true;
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
            if(!ResetAssetWithinTransaction(db,s)||db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;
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
