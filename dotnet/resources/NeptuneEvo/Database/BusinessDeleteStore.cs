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
    public sealed class BusinessDeleteSnapshot
    {
        public int Id,Uuid,Type,Price,BankId,Balance;
        public string Owner,Login,BankHolder,OwnerBusinesses,Products,Orders;
    }
    public sealed class BusinessDeleteResult
    {
        public PayoutRow Payout {get;set;}
        public List<int> Businesses {get;set;}
    }
    public static class BusinessDeleteStore
    {
        // Only the exact current asset and its exclusive reserve are removed
        // from the live ownership ledger. Historical transactions remain.
        public static BusinessDeleteResult Delete(ServerBD db,BusinessDeleteSnapshot s,Guid operation)
        {
            if(s==null||operation==Guid.Empty||s.Id<0||s.Type<0||s.Price<0||s.BankId<=0||s.Balance<0||
                string.IsNullOrWhiteSpace(s.Owner)||s.BankHolder==null||s.Products==null||s.Orders==null)return null;
            bool government=s.Owner==BusinessReleaseStore.Government;
            List<int> list=new List<int>();
            if(government)
            {
                if(s.Uuid!=0||!string.IsNullOrEmpty(s.Login)||s.OwnerBusinesses!=null)return null;
            }
            else
            {
                if(s.Uuid<=0||string.IsNullOrWhiteSpace(s.Login)||s.OwnerBusinesses==null)return null;
                try{list=JsonSerializer.Deserialize<List<int>>(s.OwnerBusinesses);}
                catch(JsonException){return null;}
                if(list==null||list.Count(x=>x==s.Id)!=1||list.Count!=list.Distinct().Count())return null;
            }
            string source=$"business-delete:{s.Id}:{operation:D}";
            using var tx=db.BeginTransaction();
            var character=db.Characters.Where(c=>c.Uuid==s.Uuid&&!c.IsDelete);
            if(!government)
            {
                var account=db.Accounts.Where(a=>a.Login==s.Login);
                if(account.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(account.Single(),s.Uuid))return null;
                if(character.Set(c=>c.Biz,c=>c.Biz).Update()!=1)return null;
                var owner=character.Single();
                if(owner.Firstname+"_"+owner.Lastname!=s.Owner||owner.Biz!=s.OwnerBusinesses)return null;
            }
            var asset=db.Businesses.Where(b=>b.Id==s.Id&&b.Owner==s.Owner&&b.Type==s.Type&&b.Sellprice==s.Price&&b.Money==s.BankId);
            if(asset.Set(b=>b.Owner,b=>b.Owner).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",s.Id))!=0)return null;
            var business=asset.Single();
            if(business.Owner!=s.Owner||business.Products!=s.Products||business.Orders!=s.Orders||
                db.Auctions.Any(a=>a.Type==1&&a.ElementId==s.Id&&!a.IsEnd))return null;
            if(db.Businesses.Any(b=>b.Id!=s.Id&&b.Money==s.BankId)||db.Houses.Any(h=>h.Bank==s.BankId))return null;
            var bank=db.Money.Where(m=>m.Id==s.BankId&&m.Type==3&&m.Holder==s.BankHolder&&m.Balance==s.Balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=s.BankHolder)return null;
            if(db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;
            if(!government)
            {
                var actual=db.Businesses.Where(b=>b.Owner==s.Owner).Select(b=>b.Id).ToList();
                if(!actual.OrderBy(x=>x).SequenceEqual(list.OrderBy(x=>x)))return null;
            }
            // A conflicting persisted claim is not permission to erase someone
            // else's list. Treat corrupted/non-JSON historical lists separately.
            if(db.Execute<int>("SELECT COUNT(*) FROM characters WHERE uuid<>@uuid AND JSON_CONTAINS(CASE WHEN JSON_VALID(biz) THEN biz ELSE '[]' END,@asset)=1",
                new DataParameter("uuid",s.Uuid),new DataParameter("asset",s.Id.ToString(CultureInfo.InvariantCulture)))!=0)return null;
            if(!government)
            {
                list.Remove(s.Id);
                if(character.Set(c=>c.Biz,JsonSerializer.Serialize(list)).Update()!=1)
                    throw new InvalidOperationException("Business delete owner list failed.");
            }
            if(s.Type==6)db.Weapons.Where(w=>w.Id==s.Id).Delete(); // existing virtual shop record only
            if(asset.Delete()!=1||bank.Set(m=>m.Balance,0).Update()!=1)
                throw new InvalidOperationException("Business deletion failed.");
            PayoutRow payout=null;
            // Keep the established full-price administrative reimbursement,
            // including owners who are offline. Government has no recipient.
            if(!government&&s.Price>0)
            {
                payout=PayoutStore.Enqueue(db,source,s.Uuid,s.Price,false,"admin business deletion");
                if(payout==null||payout.Settled)throw new InvalidOperationException("Business deletion payout receipt failed.");
            }
            tx.Commit();
            return new BusinessDeleteResult{Payout=payout,Businesses=list};
        }
    }
}
