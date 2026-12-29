using System;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public enum StockMoneyDirection { Take=1,Put=2 }
    public enum StockMoneyStatus { Applied,Rejected,ReloadRequired,TreasuryConflict }
    public sealed class StockMoneySnapshot
    {
        public FuelAuthoritySnapshot Authority;
        public StockMoneyDirection Direction;
        public int Cash,Treasury;
        public ulong Earned;
        public long StockEpoch;
        public bool Open;
        internal StockMoneySnapshot Copy()=>new StockMoneySnapshot{Authority=FuelLimitIntent.Copy(Authority),Direction=Direction,Cash=Cash,Treasury=Treasury,Earned=Earned,StockEpoch=StockEpoch,Open=Open};
    }
    public sealed class StockMoneyIntent
    {
        private readonly StockMoneySnapshot quote;
        private readonly object actor,account,character,session,member,faction,shape;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public StockMoneySnapshot Quote=>quote.Copy();
        internal StockMoneyIntent(StockMoneySnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now)
        {quote=q.Copy();actor=p;account=a;character=c;session=s;member=m;faction=f;shape=x;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(actor,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(StockMoneySnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now)
            =>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(faction,f)&&ReferenceEquals(shape,x)&&FactionStockMoneyStore.Same(quote,q);
    }
    public sealed class StockMoneyIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,StockMoneyIntent> pending=new Dictionary<int,StockMoneyIntent>();
        public StockMoneyIntent Issue(StockMoneySnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now)
        {
            if(!FactionStockMoneyStore.Valid(q)||p==null||a==null||c==null||s==null||m==null||f==null||x==null)return null;
            lock(gate)
            {
                foreach(var k in pending.Where(v=>v.Value.Expires<=now).Select(v=>v.Key).ToArray())pending.Remove(k);
                var intent=new StockMoneyIntent(q,p,a,c,s,m,f,x,now);
                pending[q.Authority.Uuid]=intent;return intent;
            }
        }
        public StockMoneyIntent Take(int uuid,Guid token,object p,object a,object c,object s,DateTime now)
        {
            lock(gate)
            {
                if(!pending.TryGetValue(uuid,out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;
                pending.Remove(uuid);return now<i.Expires?i:null;
            }
        }
        public void Cancel(int uuid,object p,object a,object c,object s,Guid? token=null)
        {
            lock(gate)if(pending.TryGetValue(uuid,out var i)&&i.Actor(p,a,c,s)&&(!token.HasValue||i.Token==token))pending.Remove(uuid);
        }
    }
    [Table("fraction_stock_money_receipts")]
    public sealed class FactionStockMoneyReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("fraction_id")] public int FractionId{get;set;}
        [Column("direction")] public int Direction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("stock_epoch")] public long StockEpoch{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("earned_before")] public ulong EarnedBefore{get;set;}
        [Column("db_earned_before")] public ulong DbEarnedBefore{get;set;}
        [Column("earned_after")] public ulong EarnedAfter{get;set;}
        [Column("treasury_persisted_before")] public int TreasuryPersistedBefore{get;set;}
        [Column("treasury_before")] public int TreasuryBefore{get;set;}
        [Column("treasury_after")] public int TreasuryAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class FactionStockMoneyStore
    {
        public static bool DefaultLeaderTake(int id)=>id>=1&&id<=5||id>=10&&id<=13||id==16||id==17;
        public static bool CanTake(FuelAuthoritySnapshot a)=>FuelBudgetStore.ValidFactionAuthority(a)&&PaidLicenseStore.CanGrantCommand(
            new PaidLicenseSnapshot{FractionId=a.FractionId,SellerRank=a.Rank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,
                Access=a.Access,Lock=a.Lock,RankAccess=a.RankAccess,Departments=a.Departments},RankToAccess.TakeMoney,DefaultLeaderTake(a.FractionId));
        public static bool Valid(StockMoneySnapshot q)=>q!=null&&FuelBudgetStore.ValidFactionAuthority(q.Authority)&&q.Open&&q.StockEpoch>=0&&q.Cash>=0&&
            (q.Direction==StockMoneyDirection.Put||q.Direction==StockMoneyDirection.Take&&CanTake(q.Authority));
        public static bool Same(StockMoneySnapshot a,StockMoneySnapshot b)=>Valid(a)&&Valid(b)&&FuelBudgetStore.SameFactionAuthority(a.Authority,b.Authority)&&
            a.Direction==b.Direction&&a.Cash==b.Cash&&a.Treasury==b.Treasury&&a.Earned==b.Earned&&a.StockEpoch==b.StockEpoch;
        public static bool TryTransfer(StockMoneyDirection direction,int amount,int cash,int treasury,ulong earned,out int cashAfter,out int treasuryAfter,out ulong earnedAfter)
        {
            cashAfter=treasuryAfter=0;earnedAfter=0;
            if(amount<=0||cash<0)return false;
            long c,t;ulong e=earned;
            if(direction==StockMoneyDirection.Put)
            {
                if(amount>cash)return false;
                c=(long)cash-amount;t=(long)treasury+amount;
            }
            else if(direction==StockMoneyDirection.Take)
            {
                if(treasury<amount||earned>ulong.MaxValue-(ulong)amount)return false;
                c=(long)cash+amount;t=(long)treasury-amount;e=earned+(ulong)amount;
            }
            else return false;
            if(c<0||c>int.MaxValue||t<int.MinValue||t>int.MaxValue)return false;
            cashAfter=(int)c;treasuryAfter=(int)t;earnedAfter=e;return true;
        }
        public static bool HasPending(ServerBD db,int fraction,int actor)=>db==null||db.GetTable<FactionStockMoneyReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.FractionId==fraction));
        public static bool CheckWalletActor(ServerBD db,FuelAuthoritySnapshot a)
        {
            if(db==null||!FuelBudgetStore.ValidFactionAuthority(a))return false;
            var login=PurchaseStore.ExactAccount(db,a.Login);
            if(login==null)return false;
            var account=db.Accounts.SingleOrDefault(x=>x.Login==login);
            var actor=db.Characters.SingleOrDefault(x=>x.Uuid==a.Uuid&&!x.IsDelete);
            return account!=null&&CompensationStore.Owns(account,a.Uuid)&&actor!=null&&actor.Firstname+"_"+actor.Lastname==a.Name&&(actor.Demorgan??0)<=0;
        }
        public static StockMoneyStatus Settle(ServerBD db,StockMoneySnapshot q,Guid operation,int amount,int treasuryBaseline,DateTime now,out FactionStockMoneyReceipt receipt)
        {
            receipt=null;
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryTransfer(q.Direction,amount,q.Cash,q.Treasury,q.Earned,out int nextCash,out int nextTreasury,out ulong nextEarned))return StockMoneyStatus.Rejected;
            string token=operation.ToString("N");int actor=q.Authority.Uuid,fraction=q.Authority.FractionId;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!FuelBudgetStore.LockFactionAuthority(db,q.Authority))return StockMoneyStatus.Rejected;
            if(db.GetTable<FactionStockMoneyReceipt>().Any(r=>r.Operation==token)||HasPending(db,fraction,actor)||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==actor||r.Second==actor))||
                (fraction==MayorTreasuryStore.City&&MayorTreasuryStore.HasPending(db))||
                db.GetTable<GovernmentStationFuelReceipt>().Any(r=>!r.Published&&(fraction==MayorTreasuryStore.City||r.Buyer==actor)))return StockMoneyStatus.Rejected;
            var chars=db.Characters.Where(c=>c.Uuid==actor&&!c.IsDelete);
            var row=chars.Single();ulong dbEarned=row.Earnedmoney??0;
            if(row.Money!=q.Cash||dbEarned>q.Earned)return StockMoneyStatus.ReloadRequired;
            var f=db.Fractions.Single(x=>x.Id==fraction);
            if(f.Money!=treasuryBaseline)return StockMoneyStatus.TreasuryConflict;
            if(chars.Where(c=>c.Money==q.Cash&&(c.Earnedmoney??0UL)==dbEarned).Set(c=>c.Money,nextCash).Set(c=>c.Earnedmoney,nextEarned).Update()!=1||
                !FractionTreasuryStore.Save(db,fraction,treasuryBaseline,nextTreasury))throw new InvalidOperationException("Faction cash stock settlement changed.");
            var r=new FactionStockMoneyReceipt{Operation=token,Actor=actor,FractionId=fraction,Direction=(int)q.Direction,Amount=amount,StockEpoch=q.StockEpoch,CashBefore=q.Cash,CashAfter=nextCash,
                EarnedBefore=q.Earned,DbEarnedBefore=dbEarned,EarnedAfter=nextEarned,TreasuryPersistedBefore=treasuryBaseline,TreasuryBefore=q.Treasury,TreasuryAfter=nextTreasury,Published=false,Created=now};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Faction cash stock receipt failed.");
            tx.Commit();receipt=r;return StockMoneyStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,FactionStockMoneyReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<FactionStockMoneyReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.FractionId==r.FractionId&&x.Direction==r.Direction&&x.Amount==r.Amount&&x.StockEpoch==r.StockEpoch&&
                x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.EarnedBefore==r.EarnedBefore&&x.DbEarnedBefore==r.DbEarnedBefore&&x.EarnedAfter==r.EarnedAfter&&
                x.TreasuryPersistedBefore==r.TreasuryPersistedBefore&&x.TreasuryBefore==r.TreasuryBefore&&x.TreasuryAfter==r.TreasuryAfter&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
