using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class AtmCashResult
    {
        public int Amount {get;set;}
        public int CashAfter {get;set;}
        public int BankAfter {get;set;}
        public int Limit {get;set;}
        public int BankId {get;set;}
    }

    // Personal wallet/account movement, not an income: conserve cash plus bank
    // and publish both persisted balances only after the same transaction commits.
    public static class AtmCashStore
    {
        public static bool TryPlan(bool deposit,int requested,long cash,long bank,out AtmCashResult result)
        {
            result=null;
            if(requested<=0||cash<0||bank<0||cash>int.MaxValue||bank>int.MaxValue)return false;
            long amount=Math.Min(requested,deposit?cash:bank);
            long cashAfter=cash+(deposit?-amount:amount),bankAfter=bank+(deposit?amount:-amount);
            if(amount<=0||cashAfter<0||bankAfter<0||cashAfter>int.MaxValue||bankAfter>int.MaxValue)return false;
            result=new AtmCashResult{Amount=(int)amount,CashAfter=(int)cashAfter,BankAfter=(int)bankAfter};
            return true;
        }
        // Preserve the established house reserve tariff; clamp only to
        // remaining reserve capacity, not to the player's available cash.
        public static bool TryPlanHouseTax(int price,int vip,int requested,long cash,long bank,out AtmCashResult result)
        {
            result=null;
            int days=vip==2?14:vip==3?21:vip==4||vip==5?28:7;
            double capacity=price/100*0.026*24*days;
            if(price<=0||capacity>int.MaxValue||requested<=0||cash<0||cash>int.MaxValue||bank<0||bank>int.MaxValue)return false;
            int limit=Convert.ToInt32(capacity);
            long amount=Math.Min(requested,limit-bank);
            if(amount<=0||amount>cash)return false;
            result=new AtmCashResult{Amount=(int)amount,CashAfter=(int)(cash-amount),BankAfter=(int)(bank+amount),Limit=limit};
            return true;
        }

        public static AtmCashResult SettleHouseTax(ServerBD db,int actor,int house,int bankId,string owner,string bankHolder,int price,int vip,int requested,int cash,int reserve,bool bankDirty)
        {
            if(db==null||actor<=0||house<0||bankId<=0||string.IsNullOrWhiteSpace(owner)||bankHolder==null||
                !TryPlanHouseTax(price,vip,requested,cash,reserve,out var plan))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var character=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@actor FOR UPDATE",new DataParameter("actor",actor)).SingleOrDefault();
            if(character==null||character.IsDelete||character.Money!=cash||character.Firstname+"_"+character.Lastname!=owner)return null;
            string id=house.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var property=db.Query<global::Database.Houses>("SELECT * FROM houses WHERE id=@house FOR UPDATE",new DataParameter("house",id)).SingleOrDefault();
            if(property==null||property.Owner!=owner||property.Bank!=bankId||property.Price!=price||
                db.Houses.Any(h=>h.Id!=id&&h.Bank==bankId)||db.Businesses.Any(b=>b.Money==bankId)||db.Characters.Any(c=>c.Bank==bankId)||
                db.Auctions.Any(a=>a.Type==0&&a.ElementId==house&&!a.IsEnd))return null;
            var persisted=db.Query<Moneys>("SELECT * FROM money WHERE id=@bank FOR UPDATE",new DataParameter("bank",bankId)).SingleOrDefault();
            if(persisted==null||persisted.Type!=2||persisted.Holder!=bankHolder||persisted.Balance<0||(!bankDirty&&persisted.Balance!=reserve))return null;
            if(db.Characters.Where(c=>c.Uuid==actor&&!c.IsDelete&&c.Money==cash).Set(c=>c.Money,plan.CashAfter).Update()!=1)return null;
            if(db.Money.Where(m=>m.Id==bankId&&m.Type==2&&m.Holder==bankHolder&&m.Balance==persisted.Balance).Set(m=>m.Balance,plan.BankAfter).Update()!=1)return null;
            tx.Commit();plan.BankId=bankId;return plan;
        }

        public static bool CheckOwner(ServerBD db,int actor,int bankId,string holder)
        {
            if(db==null||actor<=0||bankId<=0||string.IsNullOrWhiteSpace(holder))return false;
            var owners=db.Characters.Where(c=>!c.IsDelete&&c.Bank==bankId).ToArray();
            return owners.Length==1&&owners[0].Uuid==actor&&owners[0].Firstname+"_"+owners[0].Lastname==holder&&
                db.Money.Any(m=>m.Id==bankId&&m.Type==1&&m.Holder==holder);
        }
        // A dirty bank cache is an already-authorized prior balance change.
        // The caller holds the bank gate and wallet writer gate, and has
        // flushed the earlier wallet snapshot. Merge a dirty bank snapshot
        // only for the exact persisted owner, within this new transaction.
        public static AtmCashResult Settle(ServerBD db,int actor,int bankId,string holder,bool deposit,int requested,int cash,int bank,bool bankDirty)
        {
            if(db==null||actor<=0||bankId<=0||string.IsNullOrWhiteSpace(holder)||!TryPlan(deposit,requested,cash,bank,out var plan))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var owner=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@actor FOR UPDATE",new DataParameter("actor",actor)).SingleOrDefault();
            if(owner==null||owner.IsDelete||owner.Bank!=bankId||owner.Money!=cash||owner.Firstname+"_"+owner.Lastname!=holder||
                db.Characters.Count(c=>!c.IsDelete&&c.Bank==bankId)!=1)return null;
            var persisted=db.Query<Moneys>("SELECT * FROM money WHERE id=@bank FOR UPDATE",new DataParameter("bank",bankId)).SingleOrDefault();
            if(persisted==null||persisted.Type!=1||persisted.Holder!=holder||persisted.Balance<0||(!bankDirty&&persisted.Balance!=bank))return null;
            if(db.Characters.Where(c=>c.Uuid==actor&&!c.IsDelete&&c.Bank==bankId&&c.Money==cash).Set(c=>c.Money,plan.CashAfter).Update()!=1)return null;
            if(db.Money.Where(m=>m.Id==bankId&&m.Type==1&&m.Holder==holder&&m.Balance==persisted.Balance).Set(m=>m.Balance,plan.BankAfter).Update()!=1)return null;
            tx.Commit();return plan;
        }
    }
}
