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
    public sealed class PublicSafeRoundQuote
    {
        public string Operation,ConfigHash;
        public int SafeId,Initial,Remaining;
        public ulong Revision;
        public DateTime Created,OpenUntil;
        public PublicSafeRoundQuote Copy()=>(PublicSafeRoundQuote)MemberwiseClone();
        public static PublicSafeRoundQuote From(SafeAttemptReceipt r)=>r==null?null:new PublicSafeRoundQuote
        {Operation=r.Operation,ConfigHash=r.ConfigHash,SafeId=r.SafeId,Initial=r.Loot,Remaining=r.Remaining,Revision=r.Revision,Created=r.Created,OpenUntil=r.OpenUntil};
        public bool Valid=>SafeId>0&&Guid.TryParseExact(Operation,"N",out var g)&&g!=Guid.Empty&&ConfigHash?.Length==64&&
            Initial>0&&Remaining>0&&Remaining<=Initial&&Revision<ulong.MaxValue&&Revision<=(ulong)(Initial-Remaining)&&OpenUntil>Created;
        public bool Matches(SafeAttemptReceipt r)=>Valid&&r!=null&&r.Opened&&r.Published&&!r.Closed&&r.Operation==Operation&&r.SafeId==SafeId&&
            r.ConfigHash==ConfigHash&&r.Loot==Initial&&r.Remaining==Remaining&&r.Revision==Revision&&r.Created==Created&&r.OpenUntil==OpenUntil;
    }
    public sealed class PublicSafeLootSnapshot
    {
        public PublicSafeConfig Config;
        public PublicSafeRoundQuote Round;
        public int Actor;
        public string Login,Name;
        public ItemsData Equipped;
        public PublicSafeLootSnapshot Copy()=>new PublicSafeLootSnapshot{Config=Config.Copy(),Round=Round.Copy(),Actor=Actor,Login=Login,Name=Name,
            Equipped=FactionResourceTransferStore.Copy(Equipped)};
    }
    public sealed class PublicSafeLootPlan
    {
        public int Amount,BagBefore,BagAfter,RemainingAfter;
        public ulong RevisionAfter;
        public InventorySlotChange Bag;
        public InventorySlotChange Moved;
    }
    public sealed class PublicSafeLootResult
    {
        public SafeLootReceipt Receipt;
        public PublicSafeLootPlan Plan;
        public IReadOnlyList<ItemsData> ActorAfter;
    }
    [Table("public_safe_loot_receipts")]
    public sealed class SafeLootReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("opening"),NotNull] public string Opening{get;set;}
        [Column("safe_id")] public int SafeId{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login"),NotNull] public string Login{get;set;}
        [Column("name"),NotNull] public string Name{get;set;}
        [Column("config_hash"),NotNull] public string ConfigHash{get;set;}
        [Column("initial_loot")] public int InitialLoot{get;set;}
        [Column("remaining_before")] public int RemainingBefore{get;set;}
        [Column("remaining_after")] public int RemainingAfter{get;set;}
        [Column("revision_before")] public ulong RevisionBefore{get;set;}
        [Column("revision_after")] public ulong RevisionAfter{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("bag_sql_id")] public int BagSqlId{get;set;}
        [Column("bag_before")] public int BagBefore{get;set;}
        [Column("bag_after")] public int BagAfter{get;set;}
        [Column("moved_sql_id")] public int MovedSqlId{get;set;}
        [Column("moved_slot")] public int MovedSlot{get;set;}
        [Column("scope_before"),NotNull] public string ScopeBefore{get;set;}
        [Column("scope_after"),NotNull] public string ScopeAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class PublicSafeLootStore
    {
        public const short OrdinaryBag=-5,DrillBag=15;
        public const int Capacity=100;
        private static DateTime Stamp(DateTime t)=>new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerSecond);
        private static ItemsData Copy(ItemsData i)=>FactionResourceTransferStore.Copy(i);
        private static string Owner(int actor)=>"char_"+actor;
        public static bool Valid(PublicSafeLootSnapshot q)=>q!=null&&q.Round?.Valid==true&&PublicSafeStore.ValidConfig(q.Config)&&q.Config.Id==q.Round.SafeId&&
            PublicSafeStore.ConfigHash(q.Config)==q.Round.ConfigHash&&q.Actor>0&&!string.IsNullOrWhiteSpace(q.Login)&&!string.IsNullOrWhiteSpace(q.Name)&&
            (q.Equipped==null||q.Equipped.AutoId>0&&q.Equipped.DataId==Owner(q.Actor)&&q.Equipped.Location=="accessories"&&
                q.Equipped.SlotId==VirtualBagStore.AccessorySlot&&q.Equipped.ItemCount==1&&q.Equipped.ItemId.HasValue&&
                q.Equipped.ItemId!=0&&(q.Equipped.ItemData?.Length??0)<=46);
        public static bool EqualEquipped(ItemsData a,ItemsData b)=>a==null?b==null:FactionResourceTransferStore.Equal(a,b);
        public static bool Same(PublicSafeLootSnapshot a,PublicSafeLootSnapshot b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&
            PublicSafeStore.SameConfig(a.Config,b.Config)&&a.Round.Operation==b.Round.Operation&&a.Round.SafeId==b.Round.SafeId&&
            a.Round.ConfigHash==b.Round.ConfigHash&&a.Round.Initial==b.Round.Initial&&a.Round.Remaining==b.Round.Remaining&&a.Round.Revision==b.Round.Revision&&
            a.Round.Created==b.Round.Created&&a.Round.OpenUntil==b.Round.OpenUntil&&EqualEquipped(a.Equipped,b.Equipped);
        public static bool ValidScope(PublicSafeLootSnapshot q,IReadOnlyList<ItemsData> scope)=>Valid(q)&&FactionResourceTransferStore.ValidScopeFor(q.Actor,scope)&&
            EqualEquipped(q.Equipped,scope.SingleOrDefault(x=>x.Location=="accessories"&&x.SlotId==VirtualBagStore.AccessorySlot));
        public static bool TryPlan(PublicSafeLootSnapshot q,IReadOnlyList<ItemsData> scope,out PublicSafeLootPlan plan)
        {
            plan=null;
            if(!ValidScope(q,scope))return false;
            string owner=Owner(q.Actor);
            var equipped=q.Equipped;
            int existing=0;
            InventorySlotChange moved=null;
            if(equipped?.ItemId==VirtualBagStore.MoneyBagItem)
            {
                if(!VirtualBagStore.TryValue(equipped.ItemData,out existing,out _))return false;
            }
            else
            {
                // Original new-bag capacity: no other cash/drill bag anywhere
                // in the actor scope; inventory cannot already be full.
                if(equipped!=null&&equipped.ItemId!=OrdinaryBag||
                    scope.Any(x=>x.ItemId==VirtualBagStore.MoneyBagItem||x.ItemId==DrillBag))return false;
                var occupied=scope.Where(x=>x.Location=="inventory").Select(x=>x.SlotId.Value).ToHashSet();
                int free=Enumerable.Range(0,Capacity).Where(x=>!occupied.Contains((short)x)).DefaultIfEmpty(-1).First();
                if(free<0)return false;
                if(equipped!=null)
                {
                    var row=Copy(equipped);row.Location="inventory";row.SlotId=(short)free;
                    moved=new InventorySlotChange{After=row};
                }
            }
            if(!PublicSafeStore.TryLootAmount(q.Round.Remaining,existing,out int amount,out int bagAfter))return false;
            var bag=new ItemsData{AutoId=existing>0?equipped.AutoId:0,DataId=owner,Location="accessories",SlotId=VirtualBagStore.AccessorySlot,
                ItemId=VirtualBagStore.MoneyBagItem,ItemCount=1,ItemData=bagAfter.ToString(CultureInfo.InvariantCulture)};
            plan=new PublicSafeLootPlan{Amount=amount,BagBefore=existing,BagAfter=bagAfter,RemainingAfter=q.Round.Remaining-amount,
                RevisionAfter=q.Round.Revision+1,Bag=new InventorySlotChange{Before=Copy(equipped),After=bag},Moved=moved};
            return true;
        }
        public static bool HasPending(ServerBD db,int actor,int safeId)=>db==null||
            db.GetTable<SafeLootReceipt>().Any(x=>!x.Published&&(actor>0&&x.Actor==actor||safeId>0&&x.SafeId==safeId));
        private static bool LockActor(ServerBD db,PublicSafeLootSnapshot q)
        {
            var accounts=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",q.Login)).ToArray();
            if(accounts.Length!=1||accounts[0].Login!=q.Login||!CompensationStore.Owns(accounts[0],q.Actor))return false;
            var chars=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@id FOR UPDATE",new DataParameter("id",q.Actor)).ToArray();
            return chars.Length==1&&!chars[0].IsDelete&&chars[0].Firstname+"_"+chars[0].Lastname==q.Name&&(chars[0].Demorgan??0)<=0;
        }
        private static IQueryable<ItemsData> ExactItem(ServerBD db,ItemsData old)
            =>db.ItemsData.Where(x=>x.AutoId==old.AutoId&&x.DataId==old.DataId&&x.Location==old.Location&&x.SlotId==old.SlotId&&
                x.ItemId==old.ItemId&&x.ItemCount==old.ItemCount&&x.ItemData==old.ItemData);
        public static PublicSafeLootResult Claim(ServerBD db,PublicSafeLootSnapshot q,Guid operation,IReadOnlyList<ItemsData> scope,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!TryPlan(q,scope,out var plan)||now>=q.Round.OpenUntil)return null;
            string op=operation.ToString("N");int id=q.Round.SafeId,actor=q.Actor;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockActor(db,q)||!PublicSafeStore.MatchesRow(q.Config,PublicSafeStore.LockConfig(db,id)))return null;
            var active=PublicSafeStore.LockActiveRound(db,id);
            if(active.Length!=1||!q.Round.Matches(active[0])||
                db.Query<SafeLootReceipt>("SELECT * FROM public_safe_loot_receipts WHERE operation=@op OR (published=0 AND (actor=@actor OR safe_id=@safe)) FOR UPDATE",
                    new DataParameter("op",op),new DataParameter("actor",actor),new DataParameter("safe",id)).Any()||
                PublicSafeStore.HasPending(db,actor,id)||VirtualBagStore.HasPending(db,actor)||VirtualBagStore.HasConflictingPending(db,actor)||
                db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==actor||x.Second==actor))||
                !FactionResourceTransferStore.EqualScope(scope,PublicSafeStore.ReadScope(db,actor,true)))return null;
            var bag=plan.Bag.After;
            if(plan.BagBefore>0)
            {
                if(ExactItem(db,plan.Bag.Before).Set(x=>x.ItemData,bag.ItemData).Update()!=1)
                    throw new InvalidOperationException("Public safe bag update changed.");
            }
            else
            {
                if(plan.Moved!=null)
                {
                    // Preserve the exact ordinary backpack SQL identity and its
                    // nested inventory/notes; move the row, never clone it.
                    if(ExactItem(db,plan.Bag.Before).Set(x=>x.Location,"inventory").Set(x=>x.SlotId,plan.Moved.After.SlotId).Update()!=1)
                        throw new InvalidOperationException("Public safe accessory move changed.");
                }
                bag.AutoId=db.InsertWithInt32Identity(bag);
                if(bag.AutoId<=0)throw new InvalidOperationException("Public safe bag insert failed.");
            }
            if(db.GetTable<SafeAttemptReceipt>().Where(x=>x.Operation==q.Round.Operation&&x.SafeId==id&&x.ConfigHash==q.Round.ConfigHash&&
                x.Opened&&x.Published&&!x.Closed&&x.Loot==q.Round.Initial&&x.Remaining==q.Round.Remaining&&x.Revision==q.Round.Revision&&x.OpenUntil>now)
                .Set(x=>x.Remaining,plan.RemainingAfter).Set(x=>x.Revision,plan.RevisionAfter).Update()!=1)
                throw new InvalidOperationException("Public safe counter changed.");
            var after=scope.Where(x=>q.Equipped==null||x.AutoId!=q.Equipped.AutoId).Select(Copy).ToList();after.Add(Copy(bag));
            if(plan.Moved!=null)after.Add(Copy(plan.Moved.After));
            if(!FactionResourceTransferStore.ValidScopeFor(actor,after))throw new InvalidOperationException("Public safe after-scope invalid.");
            var r=new SafeLootReceipt{Operation=op,Opening=q.Round.Operation,SafeId=id,Actor=actor,Login=q.Login,Name=q.Name,ConfigHash=q.Round.ConfigHash,
                InitialLoot=q.Round.Initial,RemainingBefore=q.Round.Remaining,RemainingAfter=plan.RemainingAfter,RevisionBefore=q.Round.Revision,RevisionAfter=plan.RevisionAfter,
                Amount=plan.Amount,BagSqlId=bag.AutoId,BagBefore=plan.BagBefore,BagAfter=plan.BagAfter,MovedSqlId=plan.Moved?.After.AutoId??0,MovedSlot=plan.Moved?.After.SlotId??-1,
                ScopeBefore=FactionResourceTransferStore.ScopeHash(scope),ScopeAfter=FactionResourceTransferStore.ScopeHash(after),Published=false,Created=Stamp(now)};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Public safe loot receipt failed.");
            tx.Commit();return new PublicSafeLootResult{Receipt=r,Plan=plan,ActorAfter=after};
        }
        public static bool MarkPublished(ServerBD db,SafeLootReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<SafeLootReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Opening==r.Opening&&x.SafeId==r.SafeId&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&
                x.ConfigHash==r.ConfigHash&&x.InitialLoot==r.InitialLoot&&x.RemainingBefore==r.RemainingBefore&&x.RemainingAfter==r.RemainingAfter&&
                x.RevisionBefore==r.RevisionBefore&&x.RevisionAfter==r.RevisionAfter&&x.Amount==r.Amount&&x.BagSqlId==r.BagSqlId&&x.BagBefore==r.BagBefore&&
                x.BagAfter==r.BagAfter&&x.MovedSqlId==r.MovedSqlId&&x.MovedSlot==r.MovedSlot&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&
                x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        // Reconcile exact persisted state before normal restart discards any
        // remaining world contents. Never replay a bag grant or counter debit.
        public static bool Reconcile(ServerBD db,SafeLootReceipt r)
        {
            if(db==null||r==null||r.Published||r.Actor<=0||r.BagSqlId<=0||r.SafeId<=0||r.RevisionBefore==ulong.MaxValue||
                r.InitialLoot<=0||r.RemainingBefore<0||r.RemainingBefore>r.InitialLoot||r.RevisionBefore>(ulong)(r.InitialLoot-r.RemainingBefore)||r.RevisionAfter!=r.RevisionBefore+1||
                !PublicSafeStore.TryLootAmount(r.RemainingBefore,r.BagBefore,out int amount,out int bagAfter)||amount!=r.Amount||bagAfter!=r.BagAfter||r.RemainingAfter!=r.RemainingBefore-r.Amount)return false;
            var a=db.Accounts.SingleOrDefault(x=>x.Login==r.Login);
            var c=db.Characters.SingleOrDefault(x=>x.Uuid==r.Actor&&!x.IsDelete);
            if(a==null||a.Login!=r.Login||!CompensationStore.Owns(a,r.Actor)||c==null||c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var round=db.GetTable<SafeAttemptReceipt>().SingleOrDefault(x=>x.Operation==r.Opening);
            if(round==null||round.SafeId!=r.SafeId||round.ConfigHash!=r.ConfigHash||round.Loot!=r.InitialLoot||!round.Opened||!round.Published||round.Closed||
                round.Remaining!=r.RemainingAfter||round.Revision!=r.RevisionAfter)return false;
            var scope=PublicSafeStore.ReadScope(db,r.Actor,false);
            if(FactionResourceTransferStore.ScopeHash(scope)!=r.ScopeAfter)return false;
            var bag=scope.SingleOrDefault(x=>x.AutoId==r.BagSqlId&&x.Location=="accessories"&&x.SlotId==VirtualBagStore.AccessorySlot);
            if(bag==null||bag.ItemId!=VirtualBagStore.MoneyBagItem||bag.ItemCount!=1||bag.ItemData!=r.BagAfter.ToString(CultureInfo.InvariantCulture))return false;
            return r.MovedSqlId==0?r.MovedSlot==-1:scope.Any(x=>x.AutoId==r.MovedSqlId&&x.Location=="inventory"&&x.SlotId==r.MovedSlot&&x.ItemId==OrdinaryBag&&x.ItemCount==1);
        }
    }
}
