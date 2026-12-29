using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum BagRedemptionStatus { Applied,Rejected,ReloadRequired }
    public sealed class BagRedemptionSnapshot
    {
        public int Actor,Cash;
        public ulong Earned;
        public string Login,Name;
        public ItemsData Source;
        public BagRedemptionSnapshot Copy()=>new BagRedemptionSnapshot{Actor=Actor,Cash=Cash,Earned=Earned,Login=Login,Name=Name,Source=FactionResourceTransferStore.Copy(Source)};
    }
    public sealed class BagRedemptionIntent
    {
        private readonly object player,account,character,session,shape;
        private readonly BagRedemptionSnapshot quote;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public BagRedemptionSnapshot Quote=>quote.Copy();
        internal BagRedemptionIntent(BagRedemptionSnapshot q,object p,object a,object c,object s,object x,DateTime now)
        {quote=q.Copy();player=p;account=a;character=c;session=s;shape=x;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(BagRedemptionSnapshot q,object p,object a,object c,object s,object x,DateTime now)
            =>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(shape,x)&&VirtualBagStore.Same(quote,q);
    }
    public sealed class BagRedemptionIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,BagRedemptionIntent> pending=new Dictionary<int,BagRedemptionIntent>();
        public BagRedemptionIntent Issue(BagRedemptionSnapshot q,object p,object a,object c,object s,object x,DateTime now)
        {
            if(!VirtualBagStore.Valid(q)||p==null||a==null||c==null||s==null||x==null)return null;
            lock(gate)
            {
                foreach(int key in pending.Where(v=>v.Value.Expires<=now).Select(v=>v.Key).ToArray())pending.Remove(key);
                var intent=new BagRedemptionIntent(q,p,a,c,s,x,now);pending[q.Actor]=intent;return intent;
            }
        }
        public BagRedemptionIntent Take(int actor,Guid token,object p,object a,object c,object s,DateTime now)
        {
            lock(gate)
            {
                if(!pending.TryGetValue(actor,out var intent)||intent.Token!=token||!intent.Actor(p,a,c,s))return null;
                pending.Remove(actor);return now<intent.Expires?intent:null;
            }
        }
        public void Cancel(int actor,object p,object a,object c,object s,Guid? token=null)
        {
            lock(gate)if(pending.TryGetValue(actor,out var intent)&&intent.Actor(p,a,c,s)&&(!token.HasValue||intent.Token==token))pending.Remove(actor);
        }
    }
    [Table("virtual_bag_redemptions")]
    public sealed class BagRedemptionReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login"),NotNull] public string Login{get;set;}
        [Column("name"),NotNull] public string Name{get;set;}
        [Column("item_sql_id")] public int ItemSqlId{get;set;}
        [Column("item_data"),NotNull] public string ItemData{get;set;}
        [Column("value")] public int Value{get;set;}
        [Column("payout")] public int Payout{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("earned_before")] public ulong EarnedBefore{get;set;}
        [Column("db_earned_before")] public ulong DbEarnedBefore{get;set;}
        [Column("earned_after")] public ulong EarnedAfter{get;set;}
        [Column("scope_before"),NotNull] public string ScopeBefore{get;set;}
        [Column("scope_after"),NotNull] public string ScopeAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class VirtualBagStore
    {
        public const short MoneyBagItem=12;
        public const int AccessorySlot=8,MaximumValue=10000;
        public static bool TryValue(string data,out int value,out int payout)
        {
            value=payout=0;
            if(string.IsNullOrEmpty(data)||!int.TryParse(data,NumberStyles.None,CultureInfo.InvariantCulture,out int amount)||
                amount<1||amount>MaximumValue||amount.ToString(CultureInfo.InvariantCulture)!=data)return false;
            value=amount;payout=amount*97/100;return true;
        }
        public static bool TryBalance(int cash,ulong earned,int payout,out int afterCash,out ulong afterEarned)
        {
            afterCash=0;afterEarned=0;
            if(cash<0||payout<0||payout>MaximumValue*97/100||(long)cash+payout>int.MaxValue||earned>ulong.MaxValue-(ulong)payout)return false;
            afterCash=cash+payout;afterEarned=earned+(ulong)payout;return true;
        }
        public static bool Valid(BagRedemptionSnapshot q)=>q!=null&&q.Actor>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&
            q.Source!=null&&q.Source.AutoId>0&&q.Source.DataId=="char_"+q.Actor&&q.Source.Location=="accessories"&&q.Source.SlotId==AccessorySlot&&
            q.Source.ItemId==MoneyBagItem&&q.Source.ItemCount==1&&TryValue(q.Source.ItemData,out _,out int payout)&&TryBalance(q.Cash,q.Earned,payout,out _,out _);
        public static bool Same(BagRedemptionSnapshot a,BagRedemptionSnapshot b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&
            a.Cash==b.Cash&&a.Earned==b.Earned&&FactionResourceTransferStore.Equal(a.Source,b.Source);
        public static bool ValidScope(BagRedemptionSnapshot q,IReadOnlyList<ItemsData> scope)=>Valid(q)&&FactionResourceTransferStore.ValidScopeFor(q.Actor,scope)&&
            scope.Any(x=>FactionResourceTransferStore.Equal(x,q.Source));
        private static ItemsData[] ReadScope(ServerBD db,int actor,bool locked)
        {
            var variants=Enumerable.Range(0,16).Select(mask=>
            {
                string prefix=new string("char".Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray());
                return new DataParameter("o"+mask,prefix+"_"+actor);
            }).ToArray();
            return db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",variants.Select(x=>"@"+x.Name))+")"+(locked?" FOR UPDATE":""),variants).ToArray();
        }
        public static bool HasPending(ServerBD db,int actor,int itemId=0)=>db==null||db.GetTable<BagRedemptionReceipt>().Any(x=>!x.Published&&(x.Actor==actor||itemId>0&&x.ItemSqlId==itemId));
        // Only unresolved receipts involving this exact actor block a new
        // inventory/cash mutation; unrelated actors/faction balances do not.
        public static bool HasConflictingPending(ServerBD db,int actor)=>db==null||
            GroundDropStore.HasPending(db,actor,null)||PublicSafeStore.HasPending(db,actor,0)||
            db.GetTable<FactionStockMoneyReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<FactionResourceTransferReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<FactionCargoReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<StationFuelReceipt>().Any(x=>!x.Published&&x.Buyer==actor)||
            db.GetTable<GovernmentStationFuelReceipt>().Any(x=>!x.Published&&x.Buyer==actor)||
            db.GetTable<MechanicServiceReceipt>().Any(x=>!x.Published&&(x.Buyer==actor||x.Seller==actor))||
            db.GetTable<GasCanReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<VehicleRepairReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<VehicleEvacReceipt>().Any(x=>!x.Published&&x.Actor==actor)||
            db.GetTable<EmsHealReceipt>().Any(x=>!x.Published&&(x.Patient==actor||x.Medic==actor))||
            db.GetTable<MayorTreasuryReceipt>().Any(x=>!x.Published&&x.Actor==actor);
        public static BagRedemptionStatus Settle(ServerBD db,BagRedemptionSnapshot q,Guid operation,IReadOnlyList<ItemsData> scope,DateTime now,out BagRedemptionReceipt receipt)
        {
            receipt=null;
            if(db==null||operation==Guid.Empty||!ValidScope(q,scope)||!TryValue(q.Source.ItemData,out int value,out int payout)||!TryBalance(q.Cash,q.Earned,payout,out var nextCash,out var nextEarned))
                return BagRedemptionStatus.Rejected;
            string token=operation.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            var accounts=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",q.Login)).ToArray();
            if(accounts.Length!=1||accounts[0].Login!=q.Login||!CompensationStore.Owns(accounts[0],q.Actor))return BagRedemptionStatus.Rejected;
            var chars=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@id FOR UPDATE",new DataParameter("id",q.Actor)).ToArray();
            if(chars.Length!=1||chars[0].IsDelete||chars[0].Firstname+"_"+chars[0].Lastname!=q.Name||(chars[0].Demorgan??0)>0)return BagRedemptionStatus.Rejected;
            var actor=chars[0];ulong dbEarned=actor.Earnedmoney??0;
            if(actor.Money!=q.Cash||dbEarned>q.Earned)return BagRedemptionStatus.ReloadRequired;
            if(db.Query<BagRedemptionReceipt>("SELECT * FROM virtual_bag_redemptions WHERE operation=@op OR item_sql_id=@item OR (published=0 AND actor=@actor) FOR UPDATE",
                    new DataParameter("op",token),new DataParameter("item",q.Source.AutoId),new DataParameter("actor",q.Actor)).Any()||
                db.Query<InventoryTradeRow>("SELECT * FROM inventory_trades WHERE state=0 AND (first_uuid=@actor OR second_uuid=@actor) FOR UPDATE",new DataParameter("actor",q.Actor)).Any()||
                HasConflictingPending(db,q.Actor))return BagRedemptionStatus.Rejected;
            if(!FactionResourceTransferStore.EqualScope(scope,ReadScope(db,q.Actor,true)))return BagRedemptionStatus.Rejected;
            var expected=db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId&&x.DataId==q.Source.DataId&&x.Location=="accessories"&&x.SlotId==AccessorySlot&&x.ItemId==MoneyBagItem&&x.ItemCount==1&&x.ItemData==q.Source.ItemData);
            db.Notes.Where(x=>x.ItemId==q.Source.AutoId).Delete();
            if(expected.Delete()!=1||db.Characters.Where(x=>x.Uuid==q.Actor&&!x.IsDelete&&x.Money==q.Cash&&(x.Earnedmoney??0UL)==dbEarned)
                .Set(x=>x.Money,nextCash).Set(x=>x.Earnedmoney,nextEarned).Update()!=1)
                throw new InvalidOperationException("Virtual cash bag settlement changed.");
            var after=scope.Where(x=>x.AutoId!=q.Source.AutoId).ToArray();
            var r=new BagRedemptionReceipt{Operation=token,Actor=q.Actor,Login=q.Login,Name=q.Name,ItemSqlId=q.Source.AutoId,ItemData=q.Source.ItemData,Value=value,Payout=payout,
                CashBefore=q.Cash,CashAfter=nextCash,EarnedBefore=q.Earned,DbEarnedBefore=dbEarned,EarnedAfter=nextEarned,
                ScopeBefore=FactionResourceTransferStore.ScopeHash(scope),ScopeAfter=FactionResourceTransferStore.ScopeHash(after),Published=false,
                Created=new DateTime(now.Ticks-now.Ticks%TimeSpan.TicksPerSecond)};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Virtual cash bag receipt failed.");
            tx.Commit();receipt=r;return BagRedemptionStatus.Applied;
        }
        public static bool SameReceipt(BagRedemptionReceipt a,BagRedemptionReceipt b)=>a!=null&&b!=null&&a.Operation==b.Operation&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&
            a.ItemSqlId==b.ItemSqlId&&a.ItemData==b.ItemData&&a.Value==b.Value&&a.Payout==b.Payout&&a.CashBefore==b.CashBefore&&a.CashAfter==b.CashAfter&&
            a.EarnedBefore==b.EarnedBefore&&a.DbEarnedBefore==b.DbEarnedBefore&&a.EarnedAfter==b.EarnedAfter&&a.ScopeBefore==b.ScopeBefore&&a.ScopeAfter==b.ScopeAfter&&
            a.Created==b.Created&&!a.Published&&!b.Published;
        public static bool MarkPublished(ServerBD db,BagRedemptionReceipt r)
        {
            if(db==null||r==null||!SameReceipt(db.GetTable<BagRedemptionReceipt>().SingleOrDefault(x=>x.Operation==r.Operation),r))return false;
            return db.GetTable<BagRedemptionReceipt>().Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&
                x.ItemSqlId==r.ItemSqlId&&x.ItemData==r.ItemData&&x.Value==r.Value&&x.Payout==r.Payout&&
                x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.EarnedBefore==r.EarnedBefore&&x.DbEarnedBefore==r.DbEarnedBefore&&
                x.EarnedAfter==r.EarnedAfter&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&x.Created==r.Created&&!x.Published)
                .Set(x=>x.Published,true).Update()==1;
        }
        // Before player inventories are loaded on a fresh process, a proven
        // completed receipt needs no replay. DB contents become the new cache.
        public static bool Reconcile(ServerBD db,BagRedemptionReceipt r)
        {
            if(db==null||r==null||r.Published||r.Actor<=0||r.ItemSqlId<=0||!TryValue(r.ItemData,out int value,out int payout)||value!=r.Value||payout!=r.Payout||
                !TryBalance(r.CashBefore,r.EarnedBefore,payout,out int cash,out ulong earned)||cash!=r.CashAfter||earned!=r.EarnedAfter||r.DbEarnedBefore>r.EarnedBefore)return false;
            var account=db.Accounts.SingleOrDefault(x=>x.Login==r.Login);
            var actor=db.Characters.SingleOrDefault(x=>x.Uuid==r.Actor&&!x.IsDelete);
            return account!=null&&account.Login==r.Login&&CompensationStore.Owns(account,r.Actor)&&actor!=null&&actor.Firstname+"_"+actor.Lastname==r.Name&&
                actor.Money==r.CashAfter&&(actor.Earnedmoney??0)==r.EarnedAfter&&!db.ItemsData.Any(x=>x.AutoId==r.ItemSqlId)&&
                FactionResourceTransferStore.ScopeHash(ReadScope(db,r.Actor,false))==r.ScopeAfter;
        }
    }
}
