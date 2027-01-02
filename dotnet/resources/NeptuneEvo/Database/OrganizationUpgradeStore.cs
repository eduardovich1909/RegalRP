using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;
using NeptuneEvo.Table.Models;
namespace NeptuneEvo.Database
{
 public sealed class OrganizationUpgradeQuote
 {
    public OrgVehicleGovSaleSnapshot Auth;
    public string OrgName;
    public int Action,Price,Office,Cash,Rb;
    public bool Stock,Open;
 }
 public sealed class OrganizationUpgradeIntent
 {
    public Guid Token{get;}=Guid.NewGuid();
    public DateTime Expires{get;}
    private readonly OrganizationUpgradeQuote Q;
    private readonly object Player,Account,Character,Session,Member,Org;
    internal OrganizationUpgradeIntent(OrganizationUpgradeQuote q,object player,object a,object c,object s,object m,object o,DateTime now)
    {Q=OrganizationUpgradeStore.Copy(q);Player=player;Account=a;Character=c;Session=s;Member=m;Org=o;Expires=now.AddMinutes(5);}
    internal bool Actor(object player,object a,object c,object s)=>ReferenceEquals(Player,player)&&ReferenceEquals(Account,a)&&ReferenceEquals(Character,c)&&ReferenceEquals(Session,s);
    public bool Matches(OrganizationUpgradeQuote q,object player,object a,object c,object s,object m,object o,DateTime now)=>now<Expires&&Actor(player,a,c,s)&&ReferenceEquals(Member,m)&&ReferenceEquals(Org,o)&&OrganizationUpgradeStore.SameContext(Q,q);
 }
 public sealed class OrganizationUpgradeIntentStore
 {
    private readonly object Gate=new object();
    private readonly Dictionary<(int,int),OrganizationUpgradeIntent> Pending=new Dictionary<(int,int),OrganizationUpgradeIntent>();
    public OrganizationUpgradeIntent Issue(OrganizationUpgradeQuote q,object p,object a,object c,object s,object m,object o,DateTime now)
    {
        if(!OrganizationUpgradeStore.Context(q)||p==null||a==null||c==null||s==null||m==null||o==null)return null;
        lock(Gate){foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToArray())Pending.Remove(k);
            var intent=new OrganizationUpgradeIntent(q,p,a,c,s,m,o,now);Pending[(q.Auth.Uuid,q.Action)]=intent;return intent;}
    }
    public OrganizationUpgradeIntent Take(int actor,int action,Guid token,object p,object a,object c,object s,DateTime now)
    {
        lock(Gate){var key=(actor,action);if(!Pending.TryGetValue(key,out var intent)||intent.Token!=token||!intent.Actor(p,a,c,s))return null;Pending.Remove(key);return now<intent.Expires?intent:null;}
    }
    public void Invalidate(int actor,object p,object a,object c,object s)
    {lock(Gate)foreach(var key in Pending.Where(x=>x.Key.Item1==actor&&x.Value.Actor(p,a,c,s)).Select(x=>x.Key).ToArray())Pending.Remove(key);}
 }
 [Table("organization_upgrade_receipts")]
 public sealed class OrganizationUpgradeReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("actor_name")] public string Name{get;set;}
    [Column("org_id")] public int OrgId{get;set;}
    [Column("org_name")] public string OrgName{get;set;}
    [Column("owner_uuid")] public int Owner{get;set;}
    [Column("member_rank")] public int MemberRank{get;set;}
    [Column("joined")] public DateTime Joined{get;set;}
    [Column("action")] public int Action{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("office_before")] public int OfficeBefore{get;set;}
    [Column("office_after")] public int OfficeAfter{get;set;}
    [Column("stock_before")] public bool StockBefore{get;set;}
    [Column("stock_after")] public bool StockAfter{get;set;}
    [Column("open_stock")] public bool Open{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("rb_before")] public int RbBefore{get;set;}
    [Column("rb_after")] public int RbAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class OrganizationUpgradeStore
 {
    public static bool TryDebit(int cash,int rb,int action,int price,out int nextCash,out int nextRb)
    {
        nextCash=cash;nextRb=rb;if(cash<0||rb<0||price<0||action<1||action>3)return false;
        if(action==3){if(rb<price)return false;nextRb-=price;}else{if(cash<price)return false;nextCash-=price;}return true;
    }
    internal static OrganizationUpgradeQuote Copy(OrganizationUpgradeQuote q)
    {
        var a=q.Auth;return new OrganizationUpgradeQuote{Auth=new OrgVehicleGovSaleSnapshot{Uuid=a.Uuid,OrgId=a.OrgId,OwnerUuid=a.OwnerUuid,Login=a.Login,ActorName=a.ActorName,MemberRank=a.MemberRank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,Joined=a.Joined,Access=a.Access,Lock=a.Lock,Ranks=a.Ranks,Departments=a.Departments,OrgStatus=a.OrgStatus},
            OrgName=q.OrgName,Action=q.Action,Price=q.Price,Office=q.Office,Stock=q.Stock,Open=q.Open,Cash=q.Cash,Rb=q.Rb};
    }
    public static bool Context(OrganizationUpgradeQuote q)=>q?.Auth!=null&&q.Auth.Uuid>0&&q.Auth.OrgId>0&&q.Auth.OwnerUuid>0&&q.Auth.OrgStatus&&
        !string.IsNullOrWhiteSpace(q.Auth.Login)&&!string.IsNullOrWhiteSpace(q.Auth.ActorName)&&!string.IsNullOrWhiteSpace(q.OrgName)&&q.Auth.Joined!=DateTime.MinValue&&q.Price>=0&&q.Office>=0&&q.Office<=2&&
        (q.Action==1&&!q.Stock||q.Action==2&&q.Office==0||q.Action==3&&q.Office==1)&&OrgVehicleGovSaleStore.CanAccess(q.Auth,RankToAccess.OrgUpgrate);
    public static bool Valid(OrganizationUpgradeQuote q)=>Context(q)&&TryDebit(q.Cash,q.Rb,q.Action,q.Price,out _,out _);
    public static bool SameContext(OrganizationUpgradeQuote a,OrganizationUpgradeQuote b)
    {
        if(!Context(a)||!Context(b))return false;var x=a.Auth;var y=b.Auth;
        return a.OrgName==b.OrgName&&a.Action==b.Action&&a.Price==b.Price&&a.Office==b.Office&&a.Stock==b.Stock&&a.Open==b.Open&&x.Uuid==y.Uuid&&x.OrgId==y.OrgId&&x.OwnerUuid==y.OwnerUuid&&
            x.Login==y.Login&&x.ActorName==y.ActorName&&x.MemberRank==y.MemberRank&&x.DepartmentId==y.DepartmentId&&x.DepartmentRank==y.DepartmentRank&&x.Joined==y.Joined&&x.OrgStatus==y.OrgStatus&&
            OrgVehicleGovSaleStore.JsonEqual(x.Access,y.Access)&&OrgVehicleGovSaleStore.JsonEqual(x.Lock,y.Lock)&&OrgVehicleGovSaleStore.JsonEqual(x.Ranks,y.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(x.Departments,y.Departments);
    }
    public static bool HasPending(ServerBD db,int actor,string login,int org=0)=>db==null||db.GetTable<OrganizationUpgradeReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.Login==login||org>0&&x.OrgId==org));
    private static bool PendingOther(ServerBD db,int actor,int org,string login)=>OrganizationDissolutionStore.HasPending(db,actor,org)||OrganizationCreationStore.HasPending(db,actor,org)||
        OrganizationFleetPurchaseStore.HasPending(db,actor,org)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login)||
        db.GetTable<OrganizationCashReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||db.GetTable<OrganizationResourceReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||
        PersonalShowroomStore.HasPending(db,actor,login)||StateBusinessPurchaseStore.HasPending(db,actor)||db.Execute<int>("SELECT (SELECT COUNT(*) FROM organization_option_receipts WHERE published=0 AND (actor=@actor OR org_id=@org OR login=@login))+(SELECT COUNT(*) FROM organization_leader_receipts WHERE published=0 AND (actor=@actor OR target=@actor OR org_id=@org OR login=@login))",new DataParameter("actor",actor),new DataParameter("org",org),new DataParameter("login",login))!=0;
    private static long Second(DateTime dt)=>dt.Ticks/TimeSpan.TicksPerSecond;
    private static bool ExactRole(ServerBD db,OrganizationUpgradeQuote q,global::Database.Organizations org)
    {
        var a=q.Auth;var members=db.Orgranks.Where(x=>x.Uuid==a.Uuid);
        if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
        return org.OwnerUUID==a.OwnerUuid&&org.Status==1&&org.Name==q.OrgName&&OrgVehicleGovSaleStore.RankSnapshotMatches(org.Ranks,a.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(org.Departments,a.Departments)&&
            m.Id==a.OrgId&&m.Name==a.ActorName&&m.Rank==a.MemberRank&&m.DepartmentId==a.DepartmentId&&m.DepartmentRank==a.DepartmentRank&&m.Date.HasValue&&Second(m.Date.Value)==Second(a.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)&&OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock)&&OrgVehicleGovSaleStore.CanAccess(a,RankToAccess.OrgUpgrate);
    }
    public static OrganizationUpgradeReceipt Buy(ServerBD db,OrganizationUpgradeQuote q,Guid op,DateTime now)
    {
        if(db==null||op==Guid.Empty||!Valid(q)||!TryDebit(q.Cash,q.Rb,q.Action,q.Price,out int cash,out int rb))return null;
        var a=q.Auth;string login=PurchaseStore.ExactAccount(db,a.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;
        var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,a.Uuid)||account.Redbucks!=q.Rb)return null;
        var chars=db.Characters.Where(x=>x.Uuid==a.Uuid&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;
        var c=chars.Single();if(c.Money!=q.Cash||c.Firstname+"_"+c.Lastname!=a.ActorName||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==a.Uuid||x.Second==a.Uuid)))return null;
        var orgs=db.Organizations.Where(x=>x.Organization==a.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var org=orgs.Single();
        if(!ExactRole(db,q,org)||org.OfficeUP!=q.Office||org.Stock!=(q.Stock?1:0)||org.IsOpen!=(q.Open?1:0))return null;
        string token=op.ToString("N");
        if(db.GetTable<OrganizationUpgradeReceipt>().Any(x=>x.Operation==token)||HasPending(db,a.Uuid,login,a.OrgId)||PendingOther(db,a.Uuid,a.OrgId,login))return null;
        int officeAfter=q.Action==1?q.Office:q.Office+1;bool stockAfter=q.Stock||q.Action==1;
        if(orgs.Where(x=>x.OwnerUUID==a.OwnerUuid&&x.Status==1&&x.OfficeUP==q.Office&&x.Stock==(q.Stock?1:0)&&x.IsOpen==(q.Open?1:0)).Set(x=>x.OfficeUP,(sbyte?)officeAfter).Set(x=>x.Stock,(sbyte?)(stockAfter?1:0)).Update()!=1||
            chars.Where(x=>x.Money==q.Cash).Set(x=>x.Money,cash).Update()!=1||RbHistoryStore.Label(db,login,q.Rb,rb,RbHistoryStore.Family,()=>accounts.Where(x=>x.Redbucks==q.Rb).Set(x=>x.Redbucks,rb).Update())!=1)
            throw new InvalidOperationException("Family upgrade exact paid flags changed.");
        var r=new OrganizationUpgradeReceipt{Operation=token,Actor=a.Uuid,Login=login,Name=a.ActorName,OrgId=a.OrgId,OrgName=q.OrgName,Owner=a.OwnerUuid,MemberRank=a.MemberRank,Joined=a.Joined.AddTicks(-(a.Joined.Ticks%TimeSpan.TicksPerSecond)),Action=q.Action,Price=q.Price,
            OfficeBefore=q.Office,OfficeAfter=officeAfter,StockBefore=q.Stock,StockAfter=stockAfter,Open=q.Open,CashBefore=q.Cash,CashAfter=cash,RbBefore=q.Rb,RbAfter=rb,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Family upgrade receipt failed.");tx.Commit();return r;
    }
    public static bool MarkPublished(ServerBD db,OrganizationUpgradeReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationUpgradeReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&x.OrgName==r.OrgName&&x.Owner==r.Owner&&x.MemberRank==r.MemberRank&&x.Joined==r.Joined&&
        x.Action==r.Action&&x.Price==r.Price&&x.OfficeBefore==r.OfficeBefore&&x.OfficeAfter==r.OfficeAfter&&x.StockBefore==r.StockBefore&&x.StockAfter==r.StockAfter&&x.Open==r.Open&&
        x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,OrganizationUpgradeReceipt r)
    {
        if(db==null||r==null||r.Published)return false;using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;var accounts=db.Accounts.Where(x=>x.Login==login);
        if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return false;var a=accounts.Single();if(!PropertySaleRules.AccountOwns(a,r.Actor)||a.Redbucks!=r.RbAfter)return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter)return false;
        var orgs=db.Organizations.Where(x=>x.Organization==r.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;var org=orgs.Single();
        if(org.Status!=1||org.OwnerUUID!=r.Owner||org.Name!=r.OrgName||org.OfficeUP!=r.OfficeAfter||org.Stock!=(r.StockAfter?1:0)||org.IsOpen!=(r.Open?1:0))return false;
        var members=db.Orgranks.Where(x=>x.Uuid==r.Actor);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
        if(m.Id!=r.OrgId||m.Name!=r.Name||m.Rank!=r.MemberRank||m.Date!=r.Joined||!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
