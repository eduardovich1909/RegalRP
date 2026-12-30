using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;

namespace NeptuneEvo.Database
{
    public enum ResourceTransferStatus { Applied,Rejected,ReloadRequired,StockConflict }
    public sealed class ResourceTransferSnapshot
    {
        public FuelAuthoritySnapshot Authority;
        public FractionResourceKind Kind;
        public StockMoneyDirection Direction;
        public FractionResourceSnapshot Stock;
        public long StockEpoch;
        public bool Open;
        public ResourceTransferSnapshot Copy()=>new ResourceTransferSnapshot{Authority=FuelLimitIntent.Copy(Authority),Kind=Kind,
            Direction=Direction,Stock=Stock,StockEpoch=StockEpoch,Open=Open};
    }
    public sealed class StockMenuSnapshot
    {
        public FuelAuthoritySnapshot Authority;
        public long StockEpoch;
        public bool Open;
        public bool Valid=>FuelBudgetStore.ValidFactionAuthority(Authority)&&Open&&StockEpoch>=0;
        public StockMenuSnapshot Copy()=>new StockMenuSnapshot{Authority=FuelLimitIntent.Copy(Authority),StockEpoch=StockEpoch,Open=Open};
        public bool Same(StockMenuSnapshot other)=>other!=null&&Valid&&other.Valid&&FuelBudgetStore.SameFactionAuthority(Authority,other.Authority)&&StockEpoch==other.StockEpoch;
    }
    public abstract class StockBoundIntent
    {
        private readonly object actor,account,character,session,member,faction,shape;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        protected StockBoundIntent(object p,object a,object c,object s,object m,object f,object x,DateTime now)
        {actor=p;account=a;character=c;session=s;member=m;faction=f;shape=x;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(actor,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        protected bool Context(object p,object a,object c,object s,object m,object f,object x,DateTime now)=>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(faction,f)&&ReferenceEquals(shape,x);
    }
    public sealed class StockMenuIntent:StockBoundIntent
    {
        private readonly StockMenuSnapshot quote;
        internal StockMenuIntent(StockMenuSnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now):base(p,a,c,s,m,f,x,now){quote=q.Copy();}
        public bool Matches(StockMenuSnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now)
            =>Context(p,a,c,s,m,f,x,now)&&quote.Same(q);
    }
    public sealed class ResourceTransferIntent:StockBoundIntent
    {
        private readonly ResourceTransferSnapshot quote;
        private readonly ItemsData[] rows;
        public ResourceTransferSnapshot Quote=>quote.Copy();
        public IReadOnlyList<ItemsData> Rows=>rows.Select(FactionResourceTransferStore.Copy).ToArray();
        internal ResourceTransferIntent(ResourceTransferSnapshot q,IReadOnlyList<ItemsData> snapshots,object p,object a,object c,object s,object m,object f,object x,DateTime now):base(p,a,c,s,m,f,x,now)
        {quote=q.Copy();rows=snapshots.Select(FactionResourceTransferStore.Copy).ToArray();}
        public bool Matches(ResourceTransferSnapshot q,IReadOnlyList<ItemsData> current,object p,object a,object c,object s,object m,object f,object x,DateTime now)
            =>Context(p,a,c,s,m,f,x,now)&&FactionResourceTransferStore.Same(quote,q)&&FactionResourceTransferStore.EqualScope(rows,current);
    }
    public abstract class StockBoundStore<T> where T:StockBoundIntent
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,T> pending=new Dictionary<int,T>();
        protected T Add(int uuid,T draft,DateTime now)
        {
            lock(gate)
            {
                foreach(var key in pending.Where(v=>v.Value.Expires<=now).Select(v=>v.Key).ToArray())pending.Remove(key);
                pending[uuid]=draft;return draft;
            }
        }
        protected static bool Bound(params object[] values)=>values.All(v=>v!=null);
        public T Take(int uuid,Guid token,object p,object a,object c,object s,DateTime now)
        {
            lock(gate)
            {
                if(!pending.TryGetValue(uuid,out var d)||d.Token!=token||!d.Actor(p,a,c,s))return null;
                pending.Remove(uuid);return now<d.Expires?d:null;
            }
        }
        public void Cancel(int uuid,object p,object a,object c,object s,Guid? token=null)
        {
            lock(gate)if(pending.TryGetValue(uuid,out var d)&&d.Actor(p,a,c,s)&&(!token.HasValue||d.Token==token))pending.Remove(uuid);
        }
    }
    public sealed class StockMenuIntentStore:StockBoundStore<StockMenuIntent>
    {
        public StockMenuIntent Issue(StockMenuSnapshot q,object p,object a,object c,object s,object m,object f,object x,DateTime now)
            =>q?.Valid==true&&Bound(p,a,c,s,m,f,x)?Add(q.Authority.Uuid,new StockMenuIntent(q,p,a,c,s,m,f,x,now),now):null;
    }
    public sealed class ResourceTransferIntentStore:StockBoundStore<ResourceTransferIntent>
    {
        public ResourceTransferIntent Issue(ResourceTransferSnapshot q,IReadOnlyList<ItemsData> rows,object p,object a,object c,object s,object m,object f,object x,DateTime now)
            =>FactionResourceTransferStore.Valid(q)&&FactionResourceTransferStore.ValidScopeFor(q.Authority.Uuid,rows)&&Bound(p,a,c,s,m,f,x)?
                Add(q.Authority.Uuid,new ResourceTransferIntent(q,rows,p,a,c,s,m,f,x,now),now):null;
    }
    public sealed class ResourceTransferPlan
    {
        public FractionResourceSnapshot StockAfter;
        public int InventoryBefore,InventoryAfter;
        public IReadOnlyList<InventorySlotChange> Changes;
    }
    public sealed class ResourceTransferResult
    {
        public FactionResourceTransferReceipt Receipt;
        public ResourceTransferPlan Plan;
        public IReadOnlyList<ItemsData> After;
    }
    [Table("faction_resource_transfer_receipts")]
    public sealed class FactionResourceTransferReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("fraction_id")] public int FractionId{get;set;}
        [Column("kind")] public int Kind{get;set;}
        [Column("direction")] public int Direction{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("stock_epoch")] public long StockEpoch{get;set;}
        [Column("materials_baseline")] public int MaterialsBaseline{get;set;}
        [Column("drugs_baseline")] public int DrugsBaseline{get;set;}
        [Column("medkits_baseline")] public int MedkitsBaseline{get;set;}
        [Column("materials_before")] public int MaterialsBefore{get;set;}
        [Column("drugs_before")] public int DrugsBefore{get;set;}
        [Column("medkits_before")] public int MedkitsBefore{get;set;}
        [Column("materials_after")] public int MaterialsAfter{get;set;}
        [Column("drugs_after")] public int DrugsAfter{get;set;}
        [Column("medkits_after")] public int MedkitsAfter{get;set;}
        [Column("inventory_before")] public int InventoryBefore{get;set;}
        [Column("inventory_after")] public int InventoryAfter{get;set;}
        [Column("before_hash")] public string BeforeHash{get;set;}
        [Column("after_hash")] public string AfterHash{get;set;}
        [Column("changes_json")] public string ChangesJson{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class FactionResourceTransferStore
    {
        public const int InventorySize=100;
        public static int MaterialLimit(int id)=>id>=1&&id<=5||id>=10&&id<=13||id==16?180000:id==6||id==17?100000:id==7||id==9||id==18?200000:id==14?400000:50000;
        public static int StockLimit(FractionResourceKind kind,int id)=>kind==FractionResourceKind.Materials?MaterialLimit(id):kind==FractionResourceKind.Drugs?10000:kind==FractionResourceKind.Medkits?int.MaxValue:0;
        public static short Item(FractionResourceKind kind)=>kind==FractionResourceKind.Materials?(short)13:kind==FractionResourceKind.Drugs?(short)14:kind==FractionResourceKind.Medkits?(short)1:(short)0;
        public static int CarryLimit(FractionResourceKind kind)=>kind==FractionResourceKind.Materials?4000:kind==FractionResourceKind.Drugs?50:kind==FractionResourceKind.Medkits?10:0;
        public static RankToAccess Access(FractionResourceKind kind)=>kind==FractionResourceKind.Materials?RankToAccess.TakeMats:kind==FractionResourceKind.Drugs?RankToAccess.TakeDrugs:RankToAccess.TakeMedkits;
        public static bool CanTake(FuelAuthoritySnapshot a,FractionResourceKind kind)=>Item(kind)!=0&&FuelBudgetStore.ValidFactionAuthority(a)&&PaidLicenseStore.CanGrantCommand(
            new PaidLicenseSnapshot{FractionId=a.FractionId,SellerRank=a.Rank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,
                Access=a.Access,Lock=a.Lock,RankAccess=a.RankAccess,Departments=a.Departments},Access(kind),FactionStockMoneyStore.DefaultLeaderTake(a.FractionId));
        public static bool Valid(ResourceTransferSnapshot q)=>q!=null&&FuelBudgetStore.ValidFactionAuthority(q.Authority)&&q.Open&&q.StockEpoch>=0&&q.Stock.Valid&&Item(q.Kind)!=0&&
            (q.Direction==StockMoneyDirection.Put||q.Direction==StockMoneyDirection.Take&&CanTake(q.Authority,q.Kind));
        public static bool Same(ResourceTransferSnapshot a,ResourceTransferSnapshot b)=>Valid(a)&&Valid(b)&&FuelBudgetStore.SameFactionAuthority(a.Authority,b.Authority)&&
            a.Kind==b.Kind&&a.Direction==b.Direction&&a.Stock==b.Stock&&a.StockEpoch==b.StockEpoch;
        public static ItemsData Copy(ItemsData x)=>x==null?null:new ItemsData{AutoId=x.AutoId,DataId=x.DataId,Location=x.Location,SlotId=x.SlotId,ItemId=x.ItemId,ItemCount=x.ItemCount,ItemData=x.ItemData};
        public static bool Equal(ItemsData a,ItemsData b)=>a!=null&&b!=null&&a.AutoId==b.AutoId&&a.DataId==b.DataId&&a.Location==b.Location&&a.SlotId==b.SlotId&&a.ItemId==b.ItemId&&a.ItemCount==b.ItemCount&&(a.ItemData??"")== (b.ItemData??"");
        public static bool ValidScopeFor(int actor,IReadOnlyList<ItemsData> rows)=>actor>0&&ValidScope("char_"+actor,rows);
        private static bool ValidScope(string owner,IReadOnlyList<ItemsData> rows)
        {
            return rows!=null&&rows.Count<=4096&&rows.All(x=>x!=null&&x.AutoId>0&&x.DataId==owner&&!string.IsNullOrEmpty(x.Location)&&x.Location.Length<=24&&
              x.SlotId>=0&&(x.Location!="inventory"||x.SlotId<InventorySize)&&x.ItemId.HasValue&&x.ItemId.Value!=0&&x.ItemCount>0&&(x.ItemData?.Length??0)<=46)&&
              rows.Select(x=>x.AutoId).Distinct().Count()==rows.Count&&rows.Select(x=>(x.Location,x.SlotId)).Distinct().Count()==rows.Count;
        }
        public static bool EqualScope(IReadOnlyList<ItemsData> a,IReadOnlyList<ItemsData> b)
        {
            if(a==null||b==null||a.Count!=b.Count)return false;
            var first=a.OrderBy(x=>x.AutoId).ToArray();var second=b.OrderBy(x=>x.AutoId).ToArray();
            return first.Zip(second,Equal).All(x=>x);
        }
        public static string ScopeHash(IEnumerable<ItemsData> rows)
        {
            if(rows==null)return null;
            string json=JsonSerializer.Serialize(rows.OrderBy(x=>x.AutoId).Select(x=>new{x.AutoId,x.DataId,x.Location,x.SlotId,x.ItemId,x.ItemCount,ItemData=x.ItemData??""}).ToArray());
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-","").ToLowerInvariant();
        }
        public static bool TryPlan(ResourceTransferSnapshot q,int amount,IReadOnlyList<ItemsData> rows,out ResourceTransferPlan plan)
        {
            plan=null;
            return Valid(q)&&TryPlanFor(q.Authority.Uuid,q.Kind,q.Direction,q.Stock,StockLimit(q.Kind,q.Authority.FractionId),amount,rows,out plan);
        }
        // Shared narrow resource-counter planner, not a generic unbacked inventory allowance.
        // Caller supplies an already-authorized server-owned counter and its actual cap.
        internal static bool TryPlanFor(int actor,FractionResourceKind kind,StockMoneyDirection direction,FractionResourceSnapshot stock,int stockLimit,int amount,IReadOnlyList<ItemsData> rows,out ResourceTransferPlan plan)
        {
            plan=null;
            if(actor<=0||Item(kind)==0||stockLimit<=0||!stock.Valid||amount<=0||(direction!=StockMoneyDirection.Put&&direction!=StockMoneyDirection.Take))return false;
            string owner="char_"+actor;short id=Item(kind);int stack=CarryLimit(kind);
            if(!ValidScope(owner,rows)||rows.Any(x=>x.ItemId==id&&x.ItemCount>stack))return false;
            long delta=direction==StockMoneyDirection.Put?(long)amount:-(long)amount;
            if(!stock.TryAdjust(kind,delta,out var afterStock)||delta>0&&afterStock.Get(kind)>stockLimit)return false;
            var selected=rows.Where(x=>x.Location=="inventory"&&x.ItemId==id).OrderBy(x=>x.SlotId).ToArray();
            long total=selected.Sum(x=>(long)x.ItemCount.Value);
            if(total>int.MaxValue)return false;
            var changes=new List<InventorySlotChange>();int remaining=amount;
            if(direction==StockMoneyDirection.Put)
            {
                // Counter resources have no per-item metadata. Never erase
                // an unrelated custom identity to fund a counter deposit.
                foreach(var r in selected.Where(x=>string.IsNullOrEmpty(x.ItemData)))
                {
                    int n=Math.Min(remaining,r.ItemCount.Value);if(n<=0)break;
                    var next=n==r.ItemCount?null:Copy(r);
                    if(next!=null)next.ItemCount=r.ItemCount-n;
                    changes.Add(new InventorySlotChange{Before=Copy(r),After=next});
                    remaining-=n;
                }
            }
            else
            {
                long carried=rows.Where(x=>x.Location!="trade"&&x.ItemId==id).Sum(x=>(long)x.ItemCount.Value);
                if(carried+amount>stack)return false;
                foreach(var r in selected.Where(x=>string.IsNullOrEmpty(x.ItemData)&&x.ItemCount<stack))
                {
                    int n=Math.Min(remaining,stack-r.ItemCount.Value);if(n<=0)break;
                    var next=Copy(r);next.ItemCount+=n;
                    changes.Add(new InventorySlotChange{Before=Copy(r),After=next});remaining-=n;
                }
                var occupied=rows.Where(x=>x.Location=="inventory").Select(x=>x.SlotId.Value).ToHashSet();
                for(int slot=0;slot<InventorySize&&remaining>0;slot++)
                {
                    if(occupied.Contains((short)slot))continue;
                    int n=Math.Min(remaining,stack);
                    changes.Add(new InventorySlotChange{After=new ItemsData{AutoId=0,DataId=owner,Location="inventory",SlotId=(short)slot,ItemId=id,ItemCount=n,ItemData=""}});
                    remaining-=n;
                }
            }
            if(remaining!=0||changes.Count==0)return false;
            long actualDelta=changes.Sum(x=>(long)(x.After?.ItemCount??0)-(long)(x.Before?.ItemCount??0));
            if(actualDelta!=-delta)return false;
            long afterTotal=total-delta;
            if(afterTotal<0||afterTotal>int.MaxValue)return false;
            plan=new ResourceTransferPlan{StockAfter=afterStock,InventoryBefore=(int)total,InventoryAfter=(int)afterTotal,Changes=changes};return true;
        }
        // A separate, narrow resource transaction. Generic InventoryBatchStore
        // remains unchanged: it never permits unbacked consumption/grants.
        public static bool PendingScopeSafe(IEnumerable<int> captured,IEnumerable<int> persisted,string owner,IEnumerable<(int Id,string Owner)> pending)
        {
            if(captured==null||persisted==null||pending==null||string.IsNullOrEmpty(owner))return false;
            var exact=captured.ToHashSet();var old=persisted.ToHashSet();
            return !pending.Any(x=>!exact.Contains(x.Id)&&(x.Owner==owner||old.Contains(x.Id)));
        }
        public static bool HasPending(ServerBD db,int actor,int fraction)=>db==null||db.GetTable<FactionResourceTransferReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.FractionId==fraction));
        internal static ItemsData[] ScopeLocked(ServerBD db,string owner)
        {
            var variants=Enumerable.Range(0,16).Select(mask=>
            {
                string prefix=new string("char".Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray());
                return prefix+owner.Substring(4);
            }).Select((value,i)=>new DataParameter("o"+i,value)).ToArray();
            string sql="SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",variants.Select(v=>"@"+v.Name))+") FOR UPDATE";
            return db.Query<ItemsData>(sql,variants).ToArray();
        }
        internal static string ChangeJson(IEnumerable<InventorySlotChange> changes)=>JsonSerializer.Serialize(changes.Select(x=>new{x.Before,x.After}).ToArray());
        internal static void ApplyLockedPlan(ServerBD db,ResourceTransferPlan plan)
        {
            foreach(var change in plan.Changes)
            {
                var before=change.Before;var after=change.After;
                if(before==null)
                {
                    after.AutoId=db.InsertWithInt32Identity(after);
                    if(after.AutoId<=0)throw new InvalidOperationException("Resource inventory insert failed.");
                    continue;
                }
                var row=db.ItemsData.Where(x=>x.AutoId==before.AutoId&&x.DataId==before.DataId&&x.Location==before.Location&&x.SlotId==before.SlotId&&
                    x.ItemId==before.ItemId&&x.ItemCount==before.ItemCount&&(x.ItemData??"")== (before.ItemData??""));
                if(after==null)
                {
                    db.Notes.Where(n=>n.ItemId==before.AutoId).Delete();
                    if(row.Delete()!=1)throw new InvalidOperationException("Resource exact inventory delete failed.");
                }
                else if(row.Set(x=>x.ItemCount,after.ItemCount).Update()!=1)throw new InvalidOperationException("Resource exact inventory count changed.");
            }
        }
        public static ResourceTransferStatus Settle(ServerBD db,ResourceTransferSnapshot q,Guid op,int amount,FractionResourceSnapshot baseline,IReadOnlyList<ItemsData> snapshots,DateTime now,out ResourceTransferResult result)
        {
            result=null;
            if(db==null||op==Guid.Empty||!baseline.Valid||!TryPlan(q,amount,snapshots,out var plan))return ResourceTransferStatus.Rejected;
            int actor=q.Authority.Uuid,fid=q.Authority.FractionId;string owner="char_"+actor,token=op.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Exact account, character, membership, rank/departments and
            // fraction row locked before any inventory read or mutation.
            if(!FuelBudgetStore.LockFactionAuthority(db,q.Authority))return ResourceTransferStatus.Rejected;
            if(db.GetTable<FactionResourceTransferReceipt>().Any(r=>r.Operation==token)||HasPending(db,actor,fid)||FactionCargoStore.HasPendingForStock(db,fid)||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==actor||r.Second==actor)))return ResourceTransferStatus.Rejected;
            if(FractionResourceStore.Read(db,fid)!=baseline)return ResourceTransferStatus.StockConflict;
            var actual=ScopeLocked(db,owner);
            if(!ValidScope(owner,actual)||!EqualScope(actual,snapshots))return ResourceTransferStatus.ReloadRequired;
            // Recreate exact changed slots from the locked durable rows;
            // all selected identities/counts are server-derived.
            if(!TryPlan(q,amount,actual,out plan))return ResourceTransferStatus.Rejected;
            ApplyLockedPlan(db,plan);
            if(!FractionResourceStore.Save(db,fid,baseline,plan.StockAfter))throw new InvalidOperationException("Resource counter CAS failed.");
            var expected=actual.Where(x=>!plan.Changes.Any(ch=>ch.Before?.AutoId==x.AutoId)).Concat(plan.Changes.Where(ch=>ch.After!=null).Select(ch=>ch.After)).ToArray();
            var confirmed=ScopeLocked(db,owner);
            if(!ValidScope(owner,confirmed)||!EqualScope(expected,confirmed))throw new InvalidOperationException("Resource inventory scope changed during settlement.");
            long confirmedTotal=confirmed.Where(x=>x.Location=="inventory"&&x.ItemId==Item(q.Kind)).Sum(x=>(long)x.ItemCount.Value);
            if(confirmedTotal!=plan.InventoryAfter||FractionResourceStore.Read(db,fid)!=plan.StockAfter)
                throw new InvalidOperationException("Resource transfer opposite quantity readback disagreed.");
            var r=new FactionResourceTransferReceipt{Operation=token,Actor=actor,FractionId=fid,Kind=(int)q.Kind,Direction=(int)q.Direction,Amount=amount,StockEpoch=q.StockEpoch,
                MaterialsBaseline=baseline.Materials,DrugsBaseline=baseline.Drugs,MedkitsBaseline=baseline.Medkits,
                MaterialsBefore=q.Stock.Materials,DrugsBefore=q.Stock.Drugs,MedkitsBefore=q.Stock.Medkits,
                MaterialsAfter=plan.StockAfter.Materials,DrugsAfter=plan.StockAfter.Drugs,MedkitsAfter=plan.StockAfter.Medkits,
                InventoryBefore=plan.InventoryBefore,InventoryAfter=plan.InventoryAfter,BeforeHash=ScopeHash(actual),AfterHash=ScopeHash(confirmed),ChangesJson=ChangeJson(plan.Changes),Published=false,Created=now};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Resource transfer receipt failed.");
            tx.Commit();result=new ResourceTransferResult{Receipt=r,Plan=plan,After=confirmed};return ResourceTransferStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,FactionResourceTransferReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<FactionResourceTransferReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.FractionId==r.FractionId&&x.Kind==r.Kind&&x.Direction==r.Direction&&x.Amount==r.Amount&&x.StockEpoch==r.StockEpoch&&
                x.MaterialsBaseline==r.MaterialsBaseline&&x.DrugsBaseline==r.DrugsBaseline&&x.MedkitsBaseline==r.MedkitsBaseline&&
                x.MaterialsBefore==r.MaterialsBefore&&x.DrugsBefore==r.DrugsBefore&&x.MedkitsBefore==r.MedkitsBefore&&
                x.MaterialsAfter==r.MaterialsAfter&&x.DrugsAfter==r.DrugsAfter&&x.MedkitsAfter==r.MedkitsAfter&&x.InventoryBefore==r.InventoryBefore&&x.InventoryAfter==r.InventoryAfter&&
                x.BeforeHash==r.BeforeHash&&x.AfterHash==r.AfterHash&&x.ChangesJson==r.ChangesJson&&!x.Published).Set(x=>x.Published,true).Update()==1;
    }
}
