using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class BusinessReleaseResult
    {
        public PayoutRow Payout {get;set;}
        public List<int> Businesses {get;set;}
        public int CollectedTax {get;set;}
    }
    public static class BusinessReleaseStore
    {
        public const string Government="Государство";
        // An ownership transition, reserve reset and durable obligation are indivisible.
        // The tax argument is present only for foreclosure, never admin seizure.
        public static BusinessReleaseResult Release(ServerBD db,int id,int uuid,string owner,int type,int price,int bankId,
            string bankHolder,int balance,string expectedList,Guid operation,int? tax)
            =>ReleaseCore(db,id,uuid,owner,type,price,bankId,bankHolder,balance,expectedList,operation,tax,null,0,0,false,null,null);
        public static int SaleCompensation(int price,int vip)=>PropertySaleRules.Compensation(price,vip);
        public static BusinessReleaseResult SellToGovernment(ServerBD db,int id,int uuid,string owner,int type,int price,int bankId,
            string bankHolder,int balance,string expectedList,Guid operation,string login,int vip,int quotedAmount,bool online,
            string expectedProducts,string expectedOrders)
        {
            if(string.IsNullOrWhiteSpace(login)||!online||quotedAmount<=0||quotedAmount!=SaleCompensation(price,vip)||
                expectedProducts==null||expectedOrders==null)return null;
            return ReleaseCore(db,id,uuid,owner,type,price,bankId,bankHolder,balance,expectedList,operation,null,login,vip,quotedAmount,online,expectedProducts,expectedOrders);
        }
        private static BusinessReleaseResult ReleaseCore(ServerBD db,int id,int uuid,string owner,int type,int price,int bankId,
            string bankHolder,int balance,string expectedList,Guid operation,int? tax,string saleLogin,int vip,int quotedAmount,bool online,
            string expectedProducts,string expectedOrders)
        {
            if(id<0||uuid<=0||string.IsNullOrWhiteSpace(owner)||owner==Government||price<=0||bankId<=0||
                bankHolder==null||operation==Guid.Empty||expectedList==null||balance<0||tax.HasValue&&tax.Value<=balance)return null;
            bool sale=saleLogin!=null;
            int amount=sale?quotedAmount:Convert.ToInt32(price*0.8);
            if(amount<=0)return null;
            List<int> ids;
            try{ids=JsonSerializer.Deserialize<List<int>>(expectedList);}
            catch(JsonException){return null;}
            if(ids==null||ids.Count(x=>x==id)!=1||ids.Count!=ids.Distinct().Count())return null;
            string source=$"business-release:{id}:{operation:D}";
            using var tx=db.BeginTransaction();
            if(sale)
            {
                var account=db.Accounts.Where(a=>a.Login==saleLogin&&a.Viplvl==vip);
                if(!online||account.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||
                    !PropertySaleRules.AccountOwns(account.Single(),uuid))return null;
            }
            var character=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(character.Set(c=>c.Biz,c=>c.Biz).Update()!=1)return null;
            var row=character.Single();
            if(row.Firstname+"_"+row.Lastname!=owner||row.Biz!=expectedList)return null;
            var asset=db.Businesses.Where(b=>b.Id==id&&b.Type==type&&b.Sellprice==price&&b.Money==bankId&&b.Owner==owner);
            if(asset.Set(b=>b.Owner,b=>b.Owner).Update()!=1||db.Execute<int>("SELECT COUNT(*) FROM carwash_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",id))!=0||db.Execute<int>("SELECT COUNT(*) FROM clothes_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",id))!=0||db.Execute<int>("SELECT COUNT(*) FROM appearance_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",id))!=0||db.Execute<int>("SELECT COUNT(*) FROM pet_purchase_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",id))!=0||db.Execute<int>("SELECT COUNT(*) FROM virtual_catalog_receipts WHERE published=0 AND biz_id=@biz",new LinqToDB.Data.DataParameter("biz",id))!=0)return null;
            var business=asset.Single();
            if(business.Owner!=owner||sale&&(business.Products!=expectedProducts||business.Orders!=expectedOrders)||db.Auctions.Any(a=>a.Type==1&&a.ElementId==id&&!a.IsEnd))return null;
            if(tax.HasValue)
            {
                double rate=business.Tax??0.026;
                if(double.IsNaN(rate)||double.IsInfinity(rate)||rate<0||price/100f*rate>int.MaxValue||
                    Convert.ToInt32(price/100f*rate)!=tax.Value)return null;
            }
            // A shared reserve account is not an independent business asset.
            if(db.Businesses.Any(b=>b.Id!=id&&b.Money==bankId)||db.Houses.Any(h=>h.Bank==bankId))return null;
            var bank=db.Money.Where(m=>m.Id==bankId&&m.Type==3&&m.Holder==bankHolder&&m.Balance==balance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1||bank.Single().Holder!=bankHolder)return null;
            if(db.GetTable<PayoutRow>().Any(r=>r.Source==source))return null;
            // Do not repair unrelated ownership by overwriting a stale list.
            var actual=db.Businesses.Where(b=>b.Owner==owner).Select(b=>b.Id).ToList();
            if(!actual.OrderBy(x=>x).SequenceEqual(ids.OrderBy(x=>x)))return null;
            ids.Remove(id);
            if(character.Set(c=>c.Biz,JsonSerializer.Serialize(ids)).Update()!=1||
                asset.Set(b=>b.Owner,Government).Update()!=1||bank.Set(m=>m.Balance,0).Update()!=1)
                throw new InvalidOperationException("Business release update failed.");
            var payout=PayoutStore.Enqueue(db,source,uuid,amount,false,sale?"government business sale":tax.HasValue?"business tax foreclosure":"admin business release");
            if(payout==null||payout.Settled)throw new InvalidOperationException("Business compensation receipt failed.");
            tx.Commit();
            return new BusinessReleaseResult{Payout=payout,Businesses=ids,CollectedTax=tax.HasValue?balance:0};
        }
    }
}
