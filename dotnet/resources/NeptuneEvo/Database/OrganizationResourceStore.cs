using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class OrganizationResourceSnapshot
    {
        public OrganizationCashSnapshot Authority;
        public FractionResourceKind Kind;
        public StockMoneyDirection Direction;
        public FractionResourceSnapshot Stock;
        public OrganizationResourceSnapshot Copy()=>new OrganizationResourceSnapshot{Authority=Authority.Copy(),Kind=Kind,Direction=Direction,Stock=Stock};
    }
    public sealed class OrganizationResourceIntent:StockBoundIntent
    {
        private readonly OrganizationResourceSnapshot quote;
        private readonly ItemsData[] rows;
        public OrganizationResourceSnapshot Quote=>quote.Copy();
        public IReadOnlyList<ItemsData> Rows=>rows.Select(FactionResourceTransferStore.Copy).ToArray();
        internal OrganizationResourceIntent(OrganizationResourceSnapshot q,IReadOnlyList<ItemsData> scope,object p,object a,object c,object s,object m,object o,object x,DateTime now):base(p,a,c,s,m,o,x,now)
        {quote=q.Copy();rows=scope.Select(FactionResourceTransferStore.Copy).ToArray();}
        public bool Matches(OrganizationResourceSnapshot q,IReadOnlyList<ItemsData> scope,object p,object a,object c,object s,object m,object o,object x,DateTime now)=>
            Context(p,a,c,s,m,o,x,now)&&OrganizationResourceStore.Same(quote,q)&&FactionResourceTransferStore.EqualScope(rows,scope);
    }
    public sealed class OrganizationResourceIntentStore:StockBoundStore<OrganizationResourceIntent>
    {
        public OrganizationResourceIntent Issue(OrganizationResourceSnapshot q,IReadOnlyList<ItemsData> scope,object p,object a,object c,object s,object m,object o,object x,DateTime now)=>
            OrganizationResourceStore.Valid(q)&&FactionResourceTransferStore.ValidScopeFor(q.Authority.Actor,scope)&&Bound(p,a,c,s,m,o,x)?Add(q.Authority.Actor,new OrganizationResourceIntent(q,scope,p,a,c,s,m,o,x,now),now):null;
    }
    public sealed class OrganizationResourceResult
    {
        public OrganizationResourceReceipt Receipt;
        public ResourceTransferPlan Plan;
        public IReadOnlyList<ItemsData> After;
    }
    [Table("organization_resource_receipts")]
    public sealed class OrganizationResourceReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("owner_uuid")] public int OwnerUuid{get;set;}
        [Column("actor_login"),NotNull] public string Login{get;set;}
        [Column("actor_name"),NotNull] public string Name{get;set;}
        [Column("office_upgrade")] public int OfficeUpgrade{get;set;}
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
        [Column("before_hash"),NotNull] public string BeforeHash{get;set;}
        [Column("after_hash"),NotNull] public string AfterHash{get;set;}
        [Column("changes_json"),NotNull] public string ChangesJson{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
        [NotColumn] public FractionResourceSnapshot AfterStock=>new FractionResourceSnapshot(MaterialsAfter,DrugsAfter,MedkitsAfter);
    }
    public static class OrganizationResourceStore
    {
        // Original family caps, independently of the actor's faction and its stock size.
        public static int StockLimit(FractionResourceKind kind)=>kind==FractionResourceKind.Materials?50000:kind==FractionResourceKind.Drugs?10000:kind==FractionResourceKind.Medkits?int.MaxValue:0;
        public static bool Valid(OrganizationResourceSnapshot q)=>q!=null&&OrganizationCashStore.ValidContext(q.Authority)&&q.Stock.Valid&&StockLimit(q.Kind)>0&&
            (q.Direction==StockMoneyDirection.Put||q.Direction==StockMoneyDirection.Take);
        public static bool Same(OrganizationResourceSnapshot a,OrganizationResourceSnapshot b)=>Valid(a)&&Valid(b)&&OrganizationCashStore.SameContext(a.Authority,b.Authority)&&a.Kind==b.Kind&&a.Direction==b.Direction&&a.Stock==b.Stock;
        public static bool TryPlan(OrganizationResourceSnapshot q,int amount,IReadOnlyList<ItemsData> rows,out ResourceTransferPlan plan)
        {
            plan=null;
            if(!Valid(q)||!FactionResourceTransferStore.TryPlanFor(q.Authority.Actor,q.Kind,q.Direction,q.Stock,StockLimit(q.Kind),amount,rows,out plan))return false;
            // The family mats/drugs branch historically also counted every character
            // location (even stale trade rows) with backpacks disabled before isFreeSlots.
            if(q.Direction==StockMoneyDirection.Take&&q.Kind!=FractionResourceKind.Medkits&&
                rows.Where(x=>x.ItemId==FactionResourceTransferStore.Item(q.Kind)).Sum(x=>(long)x.ItemCount.Value)+amount>FactionResourceTransferStore.CarryLimit(q.Kind))
            {plan=null;return false;}
            return true;
        }
        public static FractionResourceSnapshot? Read(ServerBD db,int orgId)
        {
            if(db==null||orgId<=0)return null;
            var row=db.Organizations.SingleOrDefault(o=>o.Organization==orgId);
            return row!=null&&row.Mats.HasValue&&row.Drugs.HasValue&&row.MedKits.HasValue?new FractionResourceSnapshot(row.Mats.Value,row.Drugs.Value,row.MedKits.Value):(FractionResourceSnapshot?)null;
        }
        public static bool HasPending(ServerBD db,int actor,int org)=>db==null||db.GetTable<OrganizationResourceReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.OrgId==org));
        public static bool Save(ServerBD db,int org,FractionResourceSnapshot baseline,FractionResourceSnapshot next)=>db!=null&&org>0&&baseline.Valid&&next.Valid&&
            db.Organizations.Where(o=>o.Organization==org&&o.Mats==baseline.Materials&&o.Drugs==baseline.Drugs&&o.MedKits==baseline.Medkits&&
                !db.GetTable<OrganizationResourceReceipt>().Any(r=>!r.Published&&r.OrgId==org))
                .Set(o=>o.Mats,next.Materials).Set(o=>o.Drugs,next.Drugs).Set(o=>o.MedKits,next.Medkits).Update()==1;
        public static ResourceTransferStatus Settle(ServerBD db,OrganizationResourceSnapshot q,Guid op,int amount,FractionResourceSnapshot baseline,IReadOnlyList<ItemsData> snapshots,DateTime now,out OrganizationResourceResult result)
        {
            result=null;if(db==null||op==Guid.Empty||!baseline.Valid||!TryPlan(q,amount,snapshots,out var plan))return ResourceTransferStatus.Rejected;
            var a=q.Authority;int actor=a.Actor,org=a.OrgId;string owner="char_"+actor,token=op.ToString("N");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!OrganizationCashStore.LockAuthority(db,a,out string login,out _,out _))return ResourceTransferStatus.Rejected;
            if(db.GetTable<OrganizationResourceReceipt>().Any(r=>r.Operation==token)||HasPending(db,actor,org)||
                db.GetTable<FactionResourceTransferReceipt>().Any(r=>!r.Published&&r.Actor==actor)||db.GetTable<FactionCargoReceipt>().Any(r=>!r.Published&&r.Actor==actor)||
                db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&r.Actor==actor))return ResourceTransferStatus.Rejected;
            if(Read(db,org)!=baseline)return ResourceTransferStatus.StockConflict;
            var actual=FactionResourceTransferStore.ScopeLocked(db,owner);
            if(!FactionResourceTransferStore.ValidScopeFor(actor,actual)||!FactionResourceTransferStore.EqualScope(actual,snapshots))return ResourceTransferStatus.ReloadRequired;
            if(!TryPlan(q,amount,actual,out plan))return ResourceTransferStatus.Rejected;
            // Dedicated opposing quantity transfer. Generic InventoryBatchStore conservation is unchanged.
            FactionResourceTransferStore.ApplyLockedPlan(db,plan);
            if(!Save(db,org,baseline,plan.StockAfter))throw new InvalidOperationException("Family resource counter CAS failed.");
            var expected=actual.Where(x=>!plan.Changes.Any(ch=>ch.Before?.AutoId==x.AutoId)).Concat(plan.Changes.Where(ch=>ch.After!=null).Select(ch=>ch.After)).ToArray();
            var confirmed=FactionResourceTransferStore.ScopeLocked(db,owner);
            if(!FactionResourceTransferStore.ValidScopeFor(actor,confirmed)||!FactionResourceTransferStore.EqualScope(expected,confirmed)||
                confirmed.Where(x=>x.Location=="inventory"&&x.ItemId==FactionResourceTransferStore.Item(q.Kind)).Sum(x=>(long)x.ItemCount.Value)!=plan.InventoryAfter||Read(db,org)!=plan.StockAfter)
                throw new InvalidOperationException("Family resource conservation readback disagreed.");
            var r=new OrganizationResourceReceipt{Operation=token,Actor=actor,OrgId=org,OwnerUuid=a.OwnerUuid,Login=login,Name=a.Name,OfficeUpgrade=a.OfficeUpgrade,Kind=(int)q.Kind,Direction=(int)q.Direction,Amount=amount,StockEpoch=a.StockEpoch,
                MaterialsBaseline=baseline.Materials,DrugsBaseline=baseline.Drugs,MedkitsBaseline=baseline.Medkits,MaterialsBefore=q.Stock.Materials,DrugsBefore=q.Stock.Drugs,MedkitsBefore=q.Stock.Medkits,
                MaterialsAfter=plan.StockAfter.Materials,DrugsAfter=plan.StockAfter.Drugs,MedkitsAfter=plan.StockAfter.Medkits,InventoryBefore=plan.InventoryBefore,InventoryAfter=plan.InventoryAfter,
                BeforeHash=FactionResourceTransferStore.ScopeHash(actual),AfterHash=FactionResourceTransferStore.ScopeHash(confirmed),ChangesJson=FactionResourceTransferStore.ChangeJson(plan.Changes),Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Family resource receipt failed.");
            tx.Commit();result=new OrganizationResourceResult{Receipt=r,Plan=plan,After=confirmed};return ResourceTransferStatus.Applied;
        }
        public static bool MarkPublished(ServerBD db,OrganizationResourceReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationResourceReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.OrgId==r.OrgId&&x.OwnerUuid==r.OwnerUuid&&x.Login==r.Login&&x.Name==r.Name&&x.OfficeUpgrade==r.OfficeUpgrade&&
                x.Kind==r.Kind&&x.Direction==r.Direction&&x.Amount==r.Amount&&x.StockEpoch==r.StockEpoch&&x.MaterialsBaseline==r.MaterialsBaseline&&x.DrugsBaseline==r.DrugsBaseline&&x.MedkitsBaseline==r.MedkitsBaseline&&
                x.MaterialsBefore==r.MaterialsBefore&&x.DrugsBefore==r.DrugsBefore&&x.MedkitsBefore==r.MedkitsBefore&&x.MaterialsAfter==r.MaterialsAfter&&x.DrugsAfter==r.DrugsAfter&&x.MedkitsAfter==r.MedkitsAfter&&
                x.InventoryBefore==r.InventoryBefore&&x.InventoryAfter==r.InventoryAfter&&x.BeforeHash==r.BeforeHash&&x.AfterHash==r.AfterHash&&x.ChangesJson==r.ChangesJson&&x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        // At startup no prior actor's inventory cache is alive. Prove the exact durable
        // owner and full scope plus stock tuple; never replay a grant or consumption.
        public static bool Reconcile(ServerBD db,OrganizationResourceReceipt r)
        {
            if(db==null||r==null||r.Published)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!CompensationStore.Owns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(c=>c.Uuid==r.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var orgs=db.Organizations.Where(o=>o.Organization==r.OrgId);if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1||orgs.Single().OwnerUUID!=r.OwnerUuid||Read(db,r.OrgId)!=r.AfterStock)return false;
            var scope=FactionResourceTransferStore.ScopeLocked(db,"char_"+r.Actor);
            if(!FactionResourceTransferStore.ValidScopeFor(r.Actor,scope)||FactionResourceTransferStore.ScopeHash(scope)!=r.AfterHash||!MarkPublished(db,r))return false;
            tx.Commit();return true;
        }
    }
}
