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
 public sealed class OrganizationOptionQuote
 {
    public OrgVehicleGovSaleSnapshot Auth;
    public string OrgName;
    public int Action,Price,Office,Index,Mask,Cash,Rb;
    public bool Stock,Open,Crime;
 }
 public sealed class OrganizationOptionIntent
 {
    public Guid Token{get;}=Guid.NewGuid();
    public DateTime Expires{get;}
    private readonly OrganizationOptionQuote Q;
    private readonly object Player,Account,Character,Session,Member,Org;
    internal OrganizationOptionIntent(OrganizationOptionQuote q,object player,object a,object c,object s,object m,object o,DateTime now)
    {Q=OrganizationOptionStore.Copy(q);Player=player;Account=a;Character=c;Session=s;Member=m;Org=o;Expires=now.AddMinutes(5);}
    internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(Player,p)&&ReferenceEquals(Account,a)&&ReferenceEquals(Character,c)&&ReferenceEquals(Session,s);
    public bool Matches(OrganizationOptionQuote q,object p,object a,object c,object s,object m,object o,DateTime now)=>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(Member,m)&&ReferenceEquals(Org,o)&&OrganizationOptionStore.SameContext(Q,q);
 }
 public sealed class OrganizationOptionIntentStore
 {
    private readonly object Gate=new object();
    private readonly Dictionary<(int,string),OrganizationOptionIntent> Pending=new Dictionary<(int,string),OrganizationOptionIntent>();
    public OrganizationOptionIntent Issue(OrganizationOptionQuote q,string key,object p,object a,object c,object s,object m,object o,DateTime now)
    {
        if(!OrganizationOptionStore.Context(q)||key!=OrganizationOptionStore.ActionKey(q)||p==null||a==null||c==null||s==null||m==null||o==null)return null;
        lock(Gate){foreach(var k in Pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToArray())Pending.Remove(k);
            var intent=new OrganizationOptionIntent(q,p,a,c,s,m,o,now);Pending[(q.Auth.Uuid,key)]=intent;return intent;}
    }
    public OrganizationOptionIntent Take(int actor,string key,Guid token,object p,object a,object c,object s,DateTime now)
    {
        lock(Gate){var id=(actor,key);if(!Pending.TryGetValue(id,out var intent)||intent.Token!=token||!intent.Actor(p,a,c,s))return null;Pending.Remove(id);return now<intent.Expires?intent:null;}
    }
    public void Invalidate(int actor,object p,object a,object c,object s)
    {lock(Gate)foreach(var key in Pending.Where(x=>x.Key.Item1==actor&&x.Value.Actor(p,a,c,s)).Select(x=>x.Key).ToArray())Pending.Remove(key);}
 }
 [Table("organization_option_receipts")]
 public sealed class OrganizationOptionReceipt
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
    [Column("flag_index")] public int Index{get;set;}
    [Column("price")] public int Price{get;set;}
    [Column("office")] public int Office{get;set;}
    [Column("stock")] public bool Stock{get;set;}
    [Column("open_stock")] public bool Open{get;set;}
    [Column("crime_before")] public bool CrimeBefore{get;set;}
    [Column("crime_after")] public bool CrimeAfter{get;set;}
    [Column("mask_before")] public int MaskBefore{get;set;}
    [Column("mask_after")] public int MaskAfter{get;set;}
    [Column("cash_before")] public int CashBefore{get;set;}
    [Column("cash_after")] public int CashAfter{get;set;}
    [Column("rb_before")] public int RbBefore{get;set;}
    [Column("rb_after")] public int RbAfter{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public static class OrganizationOptionStore
 {
    // Existing virtual game flags only; their prices are authoritative server config,
    // no physical crafting or item behavior is introduced by this store.
    private static readonly string[] FlagKeys={"Pistol","PistolMk2","Pistol50","HeavyPistol","PumpShotgun","DoubleBarrelShotgun","SawnOffShotgun","MiniSMG","SMGMk2","MachinePistol","MicroSMG","CombatPDW","CompactRifle","AssaultRifle","Armor"};
    public static IReadOnlyList<string> Keys=>Array.AsReadOnly(FlagKeys);
    public static int Index(string key)=>Array.IndexOf(FlagKeys,key);
    public const int MaxMask=(1<<15)-1;
    public static bool TryMask(IReadOnlyDictionary<string,bool> flags,out int mask)
    {
        mask=0;if(flags==null||flags.Count!=FlagKeys.Length)return false;
        for(int i=0;i<FlagKeys.Length;i++){if(!flags.TryGetValue(FlagKeys[i],out bool value))return false;if(value)mask|=1<<i;}return true;
    }
    public static bool ReadMask(global::Database.Organizations org,out int mask)
    {
        mask=0;if(org==null)return false;
        var flags=new[]{org.PistolScheme,org.PistolMk2Scheme,org.Pistol50Scheme,org.HeavyPistolScheme,org.PumpShotgunScheme,org.DoubleBarrelShotgunScheme,
            org.SawnOffShotgunScheme,org.MiniSMGScheme,org.SMGMk2Scheme,org.MachinePistolScheme,org.MicroSMGScheme,org.CombatPDWScheme,org.CompactRifleScheme,org.AssaultRifleScheme,org.ArmorScheme};
        for(int i=0;i<flags.Length;i++){if(flags[i]!=0&&flags[i]!=1)return false;if(flags[i]==1)mask|=1<<i;}return true;
    }
    private static int SetFlag(IQueryable<global::Database.Organizations> orgs,int index)
    {
        switch(index)
        {
            case 0:return orgs.Set(x=>x.PistolScheme,(sbyte?)1).Update();
            case 1:return orgs.Set(x=>x.PistolMk2Scheme,(sbyte?)1).Update();
            case 2:return orgs.Set(x=>x.Pistol50Scheme,(sbyte?)1).Update();
            case 3:return orgs.Set(x=>x.HeavyPistolScheme,(sbyte?)1).Update();
            case 4:return orgs.Set(x=>x.PumpShotgunScheme,(sbyte?)1).Update();
            case 5:return orgs.Set(x=>x.DoubleBarrelShotgunScheme,(sbyte?)1).Update();
            case 6:return orgs.Set(x=>x.SawnOffShotgunScheme,(sbyte?)1).Update();
            case 7:return orgs.Set(x=>x.MiniSMGScheme,(sbyte?)1).Update();
            case 8:return orgs.Set(x=>x.SMGMk2Scheme,(sbyte?)1).Update();
            case 9:return orgs.Set(x=>x.MachinePistolScheme,(sbyte?)1).Update();
            case 10:return orgs.Set(x=>x.MicroSMGScheme,(sbyte?)1).Update();
            case 11:return orgs.Set(x=>x.CombatPDWScheme,(sbyte?)1).Update();
            case 12:return orgs.Set(x=>x.CompactRifleScheme,(sbyte?)1).Update();
            case 13:return orgs.Set(x=>x.AssaultRifleScheme,(sbyte?)1).Update();
            case 14:return orgs.Set(x=>x.ArmorScheme,(sbyte?)1).Update();
            default:return 0;
        }
    }
    public static string ActionKey(OrganizationOptionQuote q)=>q?.Action==1?"updtype":q?.Action==2&&q.Index>=0&&q.Index<FlagKeys.Length?FlagKeys[q.Index]:"";
    public static bool TryDebit(int cash,int rb,int action,int price,out int nextCash,out int nextRb)
    {
        nextCash=cash;nextRb=rb;if(cash<0||rb<0||price<0||action<1||action>2)return false;
        if(action==1){if(rb<price)return false;nextRb-=price;}else{if(cash<price)return false;nextCash-=price;}return true;
    }
    public static bool Context(OrganizationOptionQuote q)=>q?.Auth!=null&&q.Auth.Uuid>0&&q.Auth.OrgId>0&&q.Auth.OwnerUuid>0&&q.Auth.OrgStatus&&
        !string.IsNullOrWhiteSpace(q.Auth.Login)&&!string.IsNullOrWhiteSpace(q.Auth.ActorName)&&!string.IsNullOrWhiteSpace(q.OrgName)&&q.Auth.Joined!=DateTime.MinValue&&q.Price>=0&&q.Office>=0&&q.Office<=2&&q.Mask>=0&&q.Mask<=MaxMask&&
        (q.Action==1&&q.Index==-1&&q.Auth.Uuid==q.Auth.OwnerUuid||q.Action==2&&q.Crime&&q.Index>=0&&q.Index<FlagKeys.Length&&(q.Mask&(1<<q.Index))==0)&&OrgVehicleGovSaleStore.CanAccess(q.Auth,RankToAccess.OrgUpgrate);
    public static bool Valid(OrganizationOptionQuote q)=>Context(q)&&TryDebit(q.Cash,q.Rb,q.Action,q.Price,out _,out _);
    internal static OrganizationOptionQuote Copy(OrganizationOptionQuote q)
    {
        var a=q.Auth;return new OrganizationOptionQuote{Auth=new OrgVehicleGovSaleSnapshot{Uuid=a.Uuid,OrgId=a.OrgId,OwnerUuid=a.OwnerUuid,Login=a.Login,ActorName=a.ActorName,MemberRank=a.MemberRank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,Joined=a.Joined,Access=a.Access,Lock=a.Lock,Ranks=a.Ranks,Departments=a.Departments,OrgStatus=a.OrgStatus},
            OrgName=q.OrgName,Action=q.Action,Price=q.Price,Office=q.Office,Stock=q.Stock,Open=q.Open,Crime=q.Crime,Index=q.Index,Mask=q.Mask,Cash=q.Cash,Rb=q.Rb};
    }
    public static bool SameContext(OrganizationOptionQuote a,OrganizationOptionQuote b)
    {
        if(!Context(a)||!Context(b))return false;var x=a.Auth;var y=b.Auth;
        return a.OrgName==b.OrgName&&a.Action==b.Action&&a.Price==b.Price&&a.Office==b.Office&&a.Stock==b.Stock&&a.Open==b.Open&&a.Crime==b.Crime&&a.Index==b.Index&&a.Mask==b.Mask&&
            x.Uuid==y.Uuid&&x.OrgId==y.OrgId&&x.OwnerUuid==y.OwnerUuid&&x.Login==y.Login&&x.ActorName==y.ActorName&&x.MemberRank==y.MemberRank&&x.DepartmentId==y.DepartmentId&&x.DepartmentRank==y.DepartmentRank&&x.Joined==y.Joined&&x.OrgStatus==y.OrgStatus&&
            OrgVehicleGovSaleStore.JsonEqual(x.Access,y.Access)&&OrgVehicleGovSaleStore.JsonEqual(x.Lock,y.Lock)&&OrgVehicleGovSaleStore.JsonEqual(x.Ranks,y.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(x.Departments,y.Departments);
    }
    public static bool HasPending(ServerBD db,int actor,string login,int org=0)=>db==null||db.GetTable<OrganizationOptionReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.Login==login||org>0&&x.OrgId==org));
    private static bool PendingOther(ServerBD db,int actor,int org,string login)=>OrganizationDissolutionStore.HasPending(db,actor,org)||OrganizationCreationStore.HasPending(db,actor,org)||OrganizationUpgradeStore.HasPending(db,actor,login,org)||
        OrganizationFleetPurchaseStore.HasPending(db,actor,org)||db.GetTable<OrganizationFleetReceipt>().Any(x=>!x.Published&&x.Login==login)||db.GetTable<OrganizationCashReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||
        db.GetTable<OrganizationResourceReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.OrgId==org))||PersonalShowroomStore.HasPending(db,actor,login)||StateBusinessPurchaseStore.HasPending(db,actor)||db.Execute<int>("SELECT COUNT(*) FROM organization_leader_receipts WHERE published=0 AND (actor=@actor OR target=@actor OR org_id=@org OR login=@login)",new DataParameter("actor",actor),new DataParameter("org",org),new DataParameter("login",login))!=0;
    private static long Second(DateTime d)=>d.Ticks/TimeSpan.TicksPerSecond;
    private static bool ExactRole(ServerBD db,OrganizationOptionQuote q,global::Database.Organizations org)
    {
        var a=q.Auth;var members=db.Orgranks.Where(x=>x.Uuid==a.Uuid);
        if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
        return org.OwnerUUID==a.OwnerUuid&&org.Status==1&&org.Name==q.OrgName&&OrgVehicleGovSaleStore.RankSnapshotMatches(org.Ranks,a.Ranks)&&OrgVehicleGovSaleStore.JsonEqual(org.Departments,a.Departments)&&
            m.Id==a.OrgId&&m.Name==a.ActorName&&m.Rank==a.MemberRank&&m.DepartmentId==a.DepartmentId&&m.DepartmentRank==a.DepartmentRank&&m.Date.HasValue&&Second(m.Date.Value)==Second(a.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)&&OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock)&&OrgVehicleGovSaleStore.CanAccess(a,RankToAccess.OrgUpgrate);
    }
    public static OrganizationOptionReceipt Buy(ServerBD db,OrganizationOptionQuote q,Guid op,DateTime now)
    {
        if(db==null||op==Guid.Empty||!Valid(q)||!TryDebit(q.Cash,q.Rb,q.Action,q.Price,out int cash,out int rb))return null;
        var a=q.Auth;string login=PurchaseStore.ExactAccount(db,a.Login);if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return null;var account=accounts.Single();if(!PropertySaleRules.AccountOwns(account,a.Uuid)||account.Redbucks!=q.Rb)return null;
        var chars=db.Characters.Where(x=>x.Uuid==a.Uuid&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;var c=chars.Single();
        if(c.Money!=q.Cash||c.Firstname+"_"+c.Lastname!=a.ActorName||(c.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==a.Uuid||x.Second==a.Uuid)))return null;
        var orgs=db.Organizations.Where(x=>x.Organization==a.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return null;var org=orgs.Single();
        if(!ExactRole(db,q,org)||org.OfficeUP!=q.Office||org.Stock!=(q.Stock?1:0)||org.IsOpen!=(q.Open?1:0)||org.CrimeOptions!=(q.Crime?1:0)||!ReadMask(org,out int mask)||mask!=q.Mask)return null;
        string token=op.ToString("N");if(db.GetTable<OrganizationOptionReceipt>().Any(x=>x.Operation==token)||HasPending(db,a.Uuid,login,a.OrgId)||PendingOther(db,a.Uuid,a.OrgId,login))return null;
        bool crimeAfter=q.Action==1?!q.Crime:q.Crime;int maskAfter=q.Action==2?q.Mask|(1<<q.Index):q.Mask;
        int affected=q.Action==1?orgs.Set(x=>x.CrimeOptions,(sbyte?)(crimeAfter?1:0)).Update():SetFlag(orgs,q.Index);
        if(affected!=1||chars.Where(x=>x.Money==q.Cash).Set(x=>x.Money,cash).Update()!=1||accounts.Where(x=>x.Redbucks==q.Rb).Set(x=>x.Redbucks,rb).Update()!=1)throw new InvalidOperationException("Family option exact state changed.");
        var r=new OrganizationOptionReceipt{Operation=token,Actor=a.Uuid,Login=login,Name=a.ActorName,OrgId=a.OrgId,OrgName=q.OrgName,Owner=a.OwnerUuid,MemberRank=a.MemberRank,Joined=a.Joined.AddTicks(-(a.Joined.Ticks%TimeSpan.TicksPerSecond)),Action=q.Action,Index=q.Index,Price=q.Price,Office=q.Office,Stock=q.Stock,Open=q.Open,
            CrimeBefore=q.Crime,CrimeAfter=crimeAfter,MaskBefore=q.Mask,MaskAfter=maskAfter,CashBefore=q.Cash,CashAfter=cash,RbBefore=q.Rb,RbAfter=rb,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Family option receipt failed.");tx.Commit();return r;
    }
    // Existing free administrator command is separately authorized by its
    // original command gate; it must not race a paid transition or write later.
    public static bool AdminSet(ServerBD db,int orgId,int owner,string name,bool before,bool after,int mask)
    {
        if(db==null||orgId<=0||owner<=0||string.IsNullOrWhiteSpace(name)||before==after||mask<0||mask>MaxMask)return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var orgs=db.Organizations.Where(x=>x.Organization==orgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;var row=orgs.Single();
        if(row.OwnerUUID!=owner||row.Name!=name||row.Status!=1||row.CrimeOptions!=(before?1:0)||!ReadMask(row,out int actual)||actual!=mask||HasPending(db,0,"",orgId)||PendingOther(db,0,orgId,""))return false;
        if(orgs.Set(x=>x.CrimeOptions,(sbyte?)(after?1:0)).Update()!=1)throw new InvalidOperationException("Admin family type CAS changed.");tx.Commit();return true;
    }
    public static bool MarkPublished(ServerBD db,OrganizationOptionReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationOptionReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&x.OrgName==r.OrgName&&x.Owner==r.Owner&&x.MemberRank==r.MemberRank&&x.Joined==r.Joined&&
        x.Action==r.Action&&x.Index==r.Index&&x.Price==r.Price&&x.Office==r.Office&&x.Stock==r.Stock&&x.Open==r.Open&&x.CrimeBefore==r.CrimeBefore&&x.CrimeAfter==r.CrimeAfter&&x.MaskBefore==r.MaskBefore&&x.MaskAfter==r.MaskAfter&&
        x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.RbBefore==r.RbBefore&&x.RbAfter==r.RbAfter&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,OrganizationOptionReceipt r)
    {
        if(db==null||r==null||r.Published)return false;using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;var accounts=db.Accounts.Where(x=>x.Login==login);
        if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1)return false;var a=accounts.Single();if(!PropertySaleRules.AccountOwns(a,r.Actor)||a.Redbucks!=r.RbAfter)return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete);if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();
        if(c.Firstname+"_"+c.Lastname!=r.Name||c.Money!=r.CashAfter)return false;
        var orgs=db.Organizations.Where(x=>x.Organization==r.OrgId);if(orgs.Set(x=>x.OwnerUUID,x=>x.OwnerUUID).Update()!=1)return false;var org=orgs.Single();
        if(org.Status!=1||org.OwnerUUID!=r.Owner||org.Name!=r.OrgName||org.OfficeUP!=r.Office||org.Stock!=(r.Stock?1:0)||org.IsOpen!=(r.Open?1:0)||org.CrimeOptions!=(r.CrimeAfter?1:0)||!ReadMask(org,out int mask)||mask!=r.MaskAfter)return false;
        var members=db.Orgranks.Where(x=>x.Uuid==r.Actor);if(members.Set(x=>x.Rank,x=>x.Rank).Update()!=1)return false;var m=members.Single();
        if(m.Id!=r.OrgId||m.Name!=r.Name||m.Rank!=r.MemberRank||m.Date!=r.Joined||!MarkPublished(db,r))return false;tx.Commit();return true;
    }
 }
}
