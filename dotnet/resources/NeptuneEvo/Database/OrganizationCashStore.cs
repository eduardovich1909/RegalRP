using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class OrganizationCashSnapshot
    {
        public int Actor,OrgId,OwnerUuid,Rank,DepartmentId,DepartmentRank,OfficeUpgrade,Cash,Money;
        public string Login,Name,Access,Lock,Ranks,Departments;
        public DateTime Joined;
        public long StockEpoch;
        public ulong Earned;
        public StockMoneyDirection Direction;
        public bool Open;
        internal OrganizationCashSnapshot Copy()=>(OrganizationCashSnapshot)MemberwiseClone();
    }
    public sealed class OrganizationCashIntent
    {
        private readonly OrganizationCashSnapshot quote;
        private readonly object player,account,character,session,member,org,shape;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public OrganizationCashSnapshot Quote=>quote.Copy();
        internal OrganizationCashIntent(OrganizationCashSnapshot q,object p,object a,object c,object s,object m,object o,object x,DateTime now)
        {quote=q.Copy();player=p;account=a;character=c;session=s;member=m;org=o;shape=x;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(OrganizationCashSnapshot q,object p,object a,object c,object s,object m,object o,object x,DateTime now)=>
            now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(org,o)&&ReferenceEquals(shape,x)&&OrganizationCashStore.Same(quote,q);
    }
    public sealed class OrganizationCashIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,OrganizationCashIntent> entries=new Dictionary<int,OrganizationCashIntent>();
        public OrganizationCashIntent Issue(OrganizationCashSnapshot q,object p,object a,object c,object s,object m,object o,object x,DateTime now)
        {
            if(!OrganizationCashStore.Valid(q)||p==null||a==null||c==null||s==null||m==null||o==null||x==null)return null;
            lock(gate)
            {
                foreach(var key in entries.Where(e=>e.Value.Expires<=now).Select(e=>e.Key).ToArray())entries.Remove(key);
                var intent=new OrganizationCashIntent(q,p,a,c,s,m,o,x,now);entries[q.Actor]=intent;return intent;
            }
        }
        public OrganizationCashIntent Take(int actor,Guid token,object p,object a,object c,object s,DateTime now)
        {
            lock(gate)
            {
                if(!entries.TryGetValue(actor,out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;
                entries.Remove(actor);return now<i.Expires?i:null;
            }
        }
        public void Cancel(int actor,object p,object a,object c,object s,Guid? token=null)
        {lock(gate)if(entries.TryGetValue(actor,out var i)&&i.Actor(p,a,c,s)&&(!token.HasValue||i.Token==token))entries.Remove(actor);}
    }
    [Table("organization_cash_receipts")]
    public sealed class OrganizationCashReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("owner_uuid")] public int OwnerUuid{get;set;}
        [Column("actor_login"),NotNull] public string Login{get;set;}
        [Column("actor_name"),NotNull] public string Name{get;set;}
        [Column("office_upgrade")] public int OfficeUpgrade{get;set;}
        [Column("direction")] public int Direction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("stock_epoch")] public long StockEpoch{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("earned_before")] public ulong EarnedBefore{get;set;}
        [Column("db_earned_before")] public ulong DbEarnedBefore{get;set;}
        [Column("earned_after")] public ulong EarnedAfter{get;set;}
        [Column("money_persisted_before")] public int MoneyPersistedBefore{get;set;}
        [Column("money_before")] public int MoneyBefore{get;set;}
        [Column("money_after")] public int MoneyAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    // A legitimate PayDay reward must not disappear merely because an asynchronous
    // treasury checkpoint is holding the lease. Keep it pending until the exact lease
    // can apply it. Normal crash policy remains the existing uncheckpointed reward policy.
    public sealed class OrganizationCashCredits
    {
        private readonly ConcurrentQueue<int> queue=new ConcurrentQueue<int>();
        public bool IsQuiet=>queue.IsEmpty;
        public bool Enqueue(int amount){if(amount<=0)return false;queue.Enqueue(amount);return true;}
        public IReadOnlyList<int> Drain(FractionTreasuryState state)
        {
            var applied=new List<int>();
            using var lease=state?.TryAcquire();if(lease==null)return applied;
            while(queue.TryPeek(out int amount))
            {
                if(!OrganizationCashStore.TryCredit(lease,amount))break;
                if(!queue.TryDequeue(out int actual)||actual!=amount){lease.Freeze();throw new InvalidOperationException("Family reward queue changed.");}
                applied.Add(amount);
            }
            return applied;
        }
    }
    // Family treasury shares the checked lease protocol but owns a distinct row.
    public static class OrganizationCashStore
    {
        private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
        public static bool TryCredit(FractionTreasuryState.Lease lease,int amount)=>lease!=null&&amount>0&&lease.Adjust(amount);
        public static bool TryTransfer(StockMoneyDirection direction,int amount,int cash,int money,ulong earned,out int cashAfter,out int moneyAfter,out ulong earnedAfter)=>
            FactionStockMoneyStore.TryTransfer(direction,amount,cash,money,earned,out cashAfter,out moneyAfter,out earnedAfter);
        public static bool ValidContext(OrganizationCashSnapshot q)=>q!=null&&q.Actor>0&&q.OrgId>0&&q.OwnerUuid>0&&q.Rank>=0&&q.DepartmentId>=0&&q.DepartmentRank>=0&&
            q.OfficeUpgrade>=0&&q.OfficeUpgrade<=2&&q.StockEpoch>=0&&q.Open&&q.Joined!=DateTime.MinValue&&
            !string.IsNullOrWhiteSpace(q.Name)&&!string.IsNullOrWhiteSpace(q.Login)&&q.Name.Length<=100&&q.Login.Length<=50&&
            OrgVehicleGovSaleStore.JsonEqual(q.Access,q.Access)&&OrgVehicleGovSaleStore.JsonEqual(q.Lock,q.Lock)&&
            OrgVehicleGovSaleStore.JsonEqual(q.Ranks,q.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(q.Departments,q.Departments);
        public static bool Valid(OrganizationCashSnapshot q)=>ValidContext(q)&&q.Cash>=0&&(q.Direction==StockMoneyDirection.Put||q.Direction==StockMoneyDirection.Take);
        public static bool SameContext(OrganizationCashSnapshot a,OrganizationCashSnapshot b)=>ValidContext(a)&&ValidContext(b)&&a.Actor==b.Actor&&a.OrgId==b.OrgId&&a.OwnerUuid==b.OwnerUuid&&
            a.Login==b.Login&&a.Name==b.Name&&a.Rank==b.Rank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.Ranks,b.Ranks)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments)&&a.OfficeUpgrade==b.OfficeUpgrade&&a.StockEpoch==b.StockEpoch;
        public static bool Same(OrganizationCashSnapshot a,OrganizationCashSnapshot b)=>Valid(a)&&Valid(b)&&SameContext(a,b)&&a.Direction==b.Direction&&a.Cash==b.Cash&&a.Money==b.Money&&a.Earned==b.Earned;
        public static bool HasPending(ServerBD db,int orgId,int actor)=>db==null||db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&(r.OrgId==orgId||r.Actor==actor));
        public static bool Save(ServerBD db,int orgId,int baseline,int next)=>
            db!=null&&orgId>0&&db.Organizations.Where(o=>o.Organization==orgId&&o.Money==baseline&&
                !db.GetTable<OrganizationCashReceipt>().Any(r=>r.OrgId==orgId&&!r.Published)).Set(o=>o.Money,next).Update()==1;
        public static bool SetStockOpen(ServerBD db,int orgId,int owner,bool expected,bool next)=>db!=null&&orgId>0&&owner>0&&
            db.Organizations.Where(o=>o.Organization==orgId&&o.OwnerUUID==owner&&o.Status==1&&o.IsOpen==(expected?1:0)).Set(o=>o.IsOpen,(sbyte?)(next?1:0)).Update()==1;
        public static bool CheckWalletActor(ServerBD db,OrganizationCashSnapshot q)
        {
            if(db==null||!Valid(q))return false;
            var login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return false;
            var a=db.Accounts.SingleOrDefault(x=>x.Login==login);var c=db.Characters.SingleOrDefault(x=>x.Uuid==q.Actor&&!x.IsDelete);
            return a!=null&&CompensationStore.Owns(a,q.Actor)&&c!=null&&c.Firstname+"_"+c.Lastname==q.Name&&(c.Demorgan??0)<=0;
        }
        // Exact common family authority within a caller-owned transaction. No resource
        // or cash mutation occurs here, and no faction rank-specific take right is imposed.
        internal static bool LockAuthority(ServerBD db,OrganizationCashSnapshot q,out string login,out Characters character,out global::Database.Organizations org)
        {
            login=null;character=null;org=null;
            if(db==null||!ValidContext(q))return false;
            var exactLogin=PurchaseStore.ExactAccount(db,q.Login);if(exactLogin==null)return false;
            login=exactLogin;var accounts=db.Accounts.Where(a=>a.Login==exactLogin);
            if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!CompensationStore.Owns(accounts.Single(),q.Actor))return false;
            var chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            character=chars.Single();
            if(character.Firstname+"_"+character.Lastname!=q.Name||(character.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Actor||r.Second==q.Actor)))return false;
            var orgs=db.Organizations.Where(o=>o.Organization==q.OrgId);
            if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return false;
            org=orgs.Single();
            if(org.OwnerUUID!=q.OwnerUuid||org.Status!=1||org.IsOpen!=1||org.OfficeUP!=q.OfficeUpgrade||!OrgVehicleGovSaleStore.RankSnapshotMatches(org.Ranks,q.Ranks)||
                !OrgVehicleGovSaleStore.JsonEqual(org.Departments,q.Departments))return false;
            var members=db.Orgranks.Where(m=>m.Uuid==q.Actor);
            if(members.Set(m=>m.Rank,m=>m.Rank).Update()!=1)return false;
            var m=members.Single();
            if(m.Id!=q.OrgId||m.Name!=q.Name||m.Rank!=q.Rank||m.DepartmentId!=q.DepartmentId||m.DepartmentRank!=q.DepartmentRank||
                !m.Date.HasValue||Second(m.Date.Value)!=Second(q.Joined)||!OrgVehicleGovSaleStore.JsonEqual(m.Access,q.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,q.Lock))return false;
            return true;
        }
        // Existing family rules allow every current member of an open family stock to take/put cash.
        // No faction rank permission is imported. Persisted authority must exactly match server capture.
        public static StockMoneyStatus Settle(ServerBD db,OrganizationCashSnapshot q,Guid operation,int amount,int baseline,DateTime now,out OrganizationCashReceipt receipt)
        {
            receipt=null;
            if(db==null||!Valid(q)||operation==Guid.Empty||!TryTransfer(q.Direction,amount,q.Cash,q.Money,q.Earned,out int cashAfter,out int moneyAfter,out ulong earnedAfter))return StockMoneyStatus.Rejected;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockAuthority(db,q,out var login,out var character,out var org))return StockMoneyStatus.Rejected;
            var chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete);
            string token=operation.ToString("N");
            if(db.GetTable<OrganizationCashReceipt>().Any(r=>r.Operation==token)||HasPending(db,q.OrgId,q.Actor)||
                db.GetTable<FactionStockMoneyReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||db.GetTable<GovernmentStationFuelReceipt>().Any(r=>!r.Published&&r.Buyer==q.Actor))return StockMoneyStatus.Rejected;
            ulong dbEarned=character.Earnedmoney??0;
            if(character.Money!=q.Cash||dbEarned>q.Earned)return StockMoneyStatus.ReloadRequired;
            if(org.Money!=baseline)return StockMoneyStatus.TreasuryConflict;
            if(chars.Where(c=>c.Money==q.Cash&&(c.Earnedmoney??0UL)==dbEarned).Set(c=>c.Money,cashAfter).Set(c=>c.Earnedmoney,earnedAfter).Update()!=1||!Save(db,q.OrgId,baseline,moneyAfter))throw new InvalidOperationException("Organization cash CAS changed.");
            var r=new OrganizationCashReceipt{Operation=token,Actor=q.Actor,OrgId=q.OrgId,OwnerUuid=q.OwnerUuid,Login=login,Name=q.Name,OfficeUpgrade=q.OfficeUpgrade,Direction=(int)q.Direction,Amount=amount,StockEpoch=q.StockEpoch,CashBefore=q.Cash,CashAfter=cashAfter,EarnedBefore=q.Earned,DbEarnedBefore=dbEarned,EarnedAfter=earnedAfter,MoneyPersistedBefore=baseline,MoneyBefore=q.Money,MoneyAfter=moneyAfter,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Organization cash receipt failed.");
            tx.Commit();receipt=r;return StockMoneyStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,OrganizationCashReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationCashReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.OrgId==r.OrgId&&x.OwnerUuid==r.OwnerUuid&&x.Login==r.Login&&x.Name==r.Name&&x.OfficeUpgrade==r.OfficeUpgrade&&
                x.Direction==r.Direction&&x.Amount==r.Amount&&x.StockEpoch==r.StockEpoch&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.EarnedBefore==r.EarnedBefore&&
                x.DbEarnedBefore==r.DbEarnedBefore&&x.EarnedAfter==r.EarnedAfter&&x.MoneyPersistedBefore==r.MoneyPersistedBefore&&x.MoneyBefore==r.MoneyBefore&&x.MoneyAfter==r.MoneyAfter&&x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        // At startup no live player/cache from the previous process exists. Prove both exact durable after-values,
        // actor/owner identity and receipt before acknowledging; never grant/replay cash.
        public static bool Reconcile(ServerBD db,OrganizationCashReceipt r)
        {
            if(db==null||r==null||r.Published)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!CompensationStore.Owns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(c=>c.Uuid==r.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter||(c.Earnedmoney??0UL)!=r.EarnedAfter)return false;
            var orgs=db.Organizations.Where(o=>o.Organization==r.OrgId);if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return false;
            var org=orgs.Single();if(org.OwnerUUID!=r.OwnerUuid||org.Money!=r.MoneyAfter||!MarkPublished(db,r))return false;
            tx.Commit();return true;
        }
    }
}
