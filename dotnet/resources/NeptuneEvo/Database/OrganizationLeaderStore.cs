using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
 public sealed class OrganizationLeaderQuote
 {
    public OrgVehicleGovSaleSnapshot Actor,Target;
    public string OrgName;
    public int Price,Cash,Rb;
 }
 [Table("organization_leader_receipts")]
 public sealed class OrganizationLeaderReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("target")] public int Target{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("target_login")] public string TargetLogin{get;set;}
    [Column("actor_name")] public string Name{get;set;}
    [Column("target_name")] public string TargetName{get;set;}
    [Column("org_id")] public int OrgId{get;set;}
    [Column("org_name")] public string OrgName{get;set;}
    [Column("old_rank")] public int OldRank{get;set;}
    [Column("target_rank")] public int TargetRank{get;set;}
    [Column("joined")] public DateTime Joined{get;set;}
    [Column("target_joined")] public DateTime TargetJoined{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("cash")] public int Cash{get;set;}
    [Column("rb_before")] public int RbBefore{get;set;}
    [Column("rb_after")] public int RbAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class OrganizationLeaderStore
 {
    private static bool Member(OrgVehicleGovSaleSnapshot a)=>a!=null&&a.Uuid>0&&a.OrgId>0&&a.OrgStatus&&a.Joined!=DateTime.MinValue&&a.MemberRank>=0&&a.MemberRank<=sbyte.MaxValue&&!string.IsNullOrWhiteSpace(a.Login)&&!string.IsNullOrWhiteSpace(a.ActorName);
    public static bool Context(OrganizationLeaderQuote q)=>q!=null&&Member(q.Actor)&&Member(q.Target)&&q.Actor.Uuid!=q.Target.Uuid&&q.Actor.Uuid==q.Actor.OwnerUuid&&q.Target.OwnerUuid==q.Actor.Uuid&&q.Actor.OrgId==q.Target.OrgId&&q.Price>=0&&!string.IsNullOrWhiteSpace(q.OrgName);
    public static bool Valid(OrganizationLeaderQuote q)=>Context(q)&&q.Cash>=0&&q.Rb>=q.Price;
    private static long Second(DateTime d)=>d.Ticks/TimeSpan.TicksPerSecond;
    private static DateTime Truncate(DateTime d)=>d.AddTicks(-(d.Ticks%TimeSpan.TicksPerSecond));
    public static bool SameMember(OrgVehicleGovSaleSnapshot a,OrgVehicleGovSaleSnapshot b)=>Member(a)&&Member(b)&&a.Uuid==b.Uuid&&a.OrgId==b.OrgId&&a.OwnerUuid==b.OwnerUuid&&a.Login==b.Login&&a.ActorName==b.ActorName&&a.MemberRank==b.MemberRank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Joined==b.Joined&&
        OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.RankSnapshotMatches(a.Ranks,b.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
    public static bool SameContext(OrganizationLeaderQuote a,OrganizationLeaderQuote b)=>Context(a)&&Context(b)&&a.Price==b.Price&&a.OrgName==b.OrgName&&SameMember(a.Actor,b.Actor)&&SameMember(a.Target,b.Target);
    private static bool Exact(Orgranks m,OrgVehicleGovSaleSnapshot a)=>m.Id==a.OrgId&&m.Name==a.ActorName&&m.Rank==a.MemberRank&&m.DepartmentId==a.DepartmentId&&m.DepartmentRank==a.DepartmentRank&&m.Date.HasValue&&Second(m.Date.Value)==Second(a.Joined)&&OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)&&OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock);
    private static bool ActorRow(ServerBD db,int uuid,string name,int? cash)
    {
        var rows=db.Characters.Where(x=>x.Uuid==uuid&&!x.IsDelete);if(rows.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;
        var c=rows.Single();return c.Firstname+"_"+c.Lastname==name&&(!cash.HasValue||(c.Money==cash.Value&&(c.Demorgan??0)<=0));
    }
    public static bool HasPending(ServerBD db,int actor,string login,int org=0)=>db==null||db.GetTable<OrganizationLeaderReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.Target==actor||x.Login==login||x.TargetLogin==login||org>0&&x.OrgId==org));
    private static bool PendingOther(ServerBD db,int actor,string login,int org)=>OrganizationDissolutionStore.HasPending(db,actor,org)||OrganizationCreationStore.HasPending(db,actor,org)||OrganizationUpgradeStore.HasPending(db,actor,login,org)||OrganizationOptionStore.HasPending(db,actor,login,org)||
        OrganizationFleetPurchaseStore.HasPending(db,actor,org)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login)||db.GetTable<OrganizationCashReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||
        db.GetTable<OrganizationResourceReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||PersonalShowroomStore.HasPending(db,actor,login)||StateBusinessPurchaseStore.HasPending(db,actor);
    private static bool LockAccounts(ServerBD db,int actor,string login,int target,string targetLogin,int rb)
    {
        foreach(string key in new[]{login,targetLogin}.Distinct().OrderBy(x=>x,StringComparer.Ordinal))
        {
            var rows=db.Accounts.Where(x=>x.Login==key);if(rows.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return false;
            var a=rows.Single();if(key==login&&(!PropertySaleRules.AccountOwns(a,actor)||a.Redbucks!=rb)||key==targetLogin&&!PropertySaleRules.AccountOwns(a,target))return false;
        }return true;
    }
    public static OrganizationLeaderReceipt Buy(ServerBD db,OrganizationLeaderQuote q,Guid op,DateTime now)
    {
        if(db==null||op==Guid.Empty||!Valid(q))return null;
        var a=q.Actor;var b=q.Target;string login=PurchaseStore.ExactAccount(db,a.Login),targetLogin=PurchaseStore.ExactAccount(db,b.Login);
        if(login==null||targetLogin==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        if(!LockAccounts(db,a.Uuid,login,b.Uuid,targetLogin,q.Rb))return null;
        foreach(var m in new[]{a,b}.OrderBy(x=>x.Uuid))if(!ActorRow(db,m.Uuid,m.ActorName,m==a?q.Cash:(int?)null))return null;
        if(db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==a.Uuid||x.Second==a.Uuid)))return null;
        var orgs=db.Organizations.Where(x=>x.Organization==a.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var o=orgs.Single();
        if(o.Status!=1||o.OwnerUUID!=a.Uuid||o.Name!=q.OrgName||!OrgVehicleGovSaleStore.RankSnapshotMatches(o.Ranks,a.Ranks)||!OrgVehicleGovSaleStore.RankSnapshotMatches(o.Ranks,b.Ranks)||!OrgVehicleGovSaleStore.JsonEqual(o.Departments,a.Departments)||!OrgVehicleGovSaleStore.JsonEqual(o.Departments,b.Departments)||db.Organizations.Any(x=>x.Status==1&&x.Organization!=a.OrgId&&(x.OwnerUUID==a.Uuid||x.OwnerUUID==b.Uuid)))return null;
        foreach(var m in new[]{a,b}.OrderBy(x=>x.Uuid)){var rows=db.Orgranks.Where(x=>x.Uuid==m.Uuid);if(rows.Set(x=>x.Rank,x=>x.Rank).Update()!=1||!Exact(rows.Single(),m))return null;}
        string token=op.ToString("N");if(db.GetTable<OrganizationLeaderReceipt>().Any(x=>x.Operation==token)||HasPending(db,a.Uuid,login,a.OrgId)||HasPending(db,b.Uuid,targetLogin,a.OrgId)||PendingOther(db,a.Uuid,login,a.OrgId)||PendingOther(db,b.Uuid,targetLogin,a.OrgId))return null;
        if(db.Orgranks.Where(x=>x.Uuid==a.Uuid&&x.Id==a.OrgId&&x.Rank==a.MemberRank).Set(x=>x.Rank,(sbyte)b.MemberRank).Update()!=1||
            db.Orgranks.Where(x=>x.Uuid==b.Uuid&&x.Id==a.OrgId&&x.Rank==b.MemberRank).Set(x=>x.Rank,(sbyte)a.MemberRank).Update()!=1||
            orgs.Where(x=>x.OwnerUUID==a.Uuid).Set(x=>x.OwnerUUID,b.Uuid).Update()!=1||
            db.Accounts.Where(x=>x.Login==login&&x.Redbucks==q.Rb).Set(x=>x.Redbucks,q.Rb-q.Price).Update()!=1)throw new InvalidOperationException("Family leader exact state changed.");
        var r=new OrganizationLeaderReceipt{Operation=token,Actor=a.Uuid,Target=b.Uuid,Login=login,TargetLogin=targetLogin,Name=a.ActorName,TargetName=b.ActorName,OrgId=a.OrgId,OrgName=q.OrgName,OldRank=a.MemberRank,TargetRank=b.MemberRank,Joined=Truncate(a.Joined),TargetJoined=Truncate(b.Joined),Price=q.Price,Cash=q.Cash,RbBefore=q.Rb,RbAfter=q.Rb-q.Price,Created=Truncate(now)};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Family leader receipt failed.");tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,OrganizationLeaderReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationLeaderReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Target==r.Target&&x.Login==r.Login&&x.TargetLogin==r.TargetLogin&&x.Name==r.Name&&x.TargetName==r.TargetName&&x.OrgId==r.OrgId&&x.OrgName==r.OrgName&&x.OldRank==r.OldRank&&x.TargetRank==r.TargetRank&&x.Joined==r.Joined&&x.TargetJoined==r.TargetJoined&&x.Price==r.Price&&x.Cash==r.Cash&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,OrganizationLeaderReceipt r)
    {
        if(db==null||r==null||r.Published)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        if(PurchaseStore.ExactAccount(db,r.Login)!=r.Login||PurchaseStore.ExactAccount(db,r.TargetLogin)!=r.TargetLogin||!LockAccounts(db,r.Actor,r.Login,r.Target,r.TargetLogin,r.RbAfter))return false;
        foreach(var id in new[]{r.Actor,r.Target}.OrderBy(x=>x))if(!ActorRow(db,id,id==r.Actor?r.Name:r.TargetName,id==r.Actor?r.Cash:(int?)null))return false;
        var orgs=db.Organizations.Where(x=>x.Organization==r.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;var o=orgs.Single();
        if(o.Status!=1||o.OwnerUUID!=r.Target||o.Name!=r.OrgName)return false;
        foreach(var id in new[]{r.Actor,r.Target}.OrderBy(x=>x)){var rows=db.Orgranks.Where(x=>x.Uuid==id);if(rows.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=rows.Single();if(m.Id!=r.OrgId||m.Name!=(id==r.Actor?r.Name:r.TargetName)||m.Rank!=(id==r.Actor?r.TargetRank:r.OldRank)||m.Date!=(id==r.Actor?r.Joined:r.TargetJoined))return false;}
        if(!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
