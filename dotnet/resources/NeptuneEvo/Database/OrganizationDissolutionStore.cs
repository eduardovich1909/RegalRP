using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    public sealed class OrganizationDissolutionQuote
    {
        public int Actor,OrgId,OfficeUpgrade,CreatePrice,OfficePrice,StockPrice,Refund,OwnerRank;
        public bool Stock,Open;
        public string Login,Name,OrgName;
        public DateTime Founded,Joined;
        internal OrganizationDissolutionQuote Copy()=>(OrganizationDissolutionQuote)MemberwiseClone();
    }
    public sealed class OrganizationDissolutionIntent
    {
        private readonly OrganizationDissolutionQuote quote;
        private readonly object player,account,character,session,member,org;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public OrganizationDissolutionQuote Quote=>quote.Copy();
        internal OrganizationDissolutionIntent(OrganizationDissolutionQuote q,object p,object a,object c,object s,object m,object o,DateTime now)
        {quote=q.Copy();player=p;account=a;character=c;session=s;member=m;org=o;Expires=now.AddMinutes(5);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(OrganizationDissolutionQuote q,object p,object a,object c,object s,object m,object o,DateTime now)=>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(org,o)&&OrganizationDissolutionStore.Same(quote,q);
    }
    public sealed class OrganizationDissolutionIntentStore
    {
        private readonly object gate=new object();private readonly Dictionary<int,OrganizationDissolutionIntent> entries=new Dictionary<int,OrganizationDissolutionIntent>();
        public OrganizationDissolutionIntent Issue(OrganizationDissolutionQuote q,object p,object a,object c,object s,object m,object o,DateTime now)
        {
            if(!OrganizationDissolutionStore.Valid(q)||p==null||a==null||c==null||s==null||m==null||o==null)return null;
            lock(gate){foreach(var k in entries.Where(e=>e.Value.Expires<=now).Select(e=>e.Key).ToArray())entries.Remove(k);var i=new OrganizationDissolutionIntent(q,p,a,c,s,m,o,now);entries[q.Actor]=i;return i;}
        }
        public OrganizationDissolutionIntent Take(int actor,Guid token,object p,object a,object c,object s,DateTime now)
        {lock(gate){if(!entries.TryGetValue(actor,out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;entries.Remove(actor);return now<i.Expires?i:null;}}
    }
    public sealed class OrganizationDissolutionMember
    {
        public int Uuid{get;set;}
        public int OrgId{get;set;}
        public string Name{get;set;}
        public int Rank{get;set;}
        public int DepartmentId{get;set;}
        public int DepartmentRank{get;set;}
        public DateTime Joined{get;set;}
        public string Access{get;set;}
        public string Lock{get;set;}
    }
    public sealed class OrganizationDissolutionSnapshot
    {
        public OrganizationDissolutionQuote Quote;
        public int Cash,MoneyBaseline,MoneyRetained,BlipId;
        public ulong Earned;
        public FractionResourceSnapshot ResourceBaseline,ResourceRetained;
        public OrganizationDissolutionMember[] Members;
    }
    [Table("organization_dissolution_receipts")]
    public sealed class OrganizationDissolutionReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("actor_login"),NotNull] public string Login{get;set;}
        [Column("actor_name"),NotNull] public string Name{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("org_name"),NotNull] public string OrgName{get;set;}
        [Column("founded")] public DateTime Founded{get;set;}
        [Column("office_upgrade")] public int OfficeUpgrade{get;set;}
        [Column("stock")] public bool Stock{get;set;}
        [Column("open")] public bool Open{get;set;}
        [Column("create_price")] public int CreatePrice{get;set;}
        [Column("office_price")] public int OfficePrice{get;set;}
        [Column("stock_price")] public int StockPrice{get;set;}
        [Column("refund")] public int Refund{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("earned_before")] public ulong EarnedBefore{get;set;}
        [Column("earned_db_before")] public ulong EarnedDbBefore{get;set;}
        [Column("earned_after")] public ulong EarnedAfter{get;set;}
        [Column("money_baseline")] public int MoneyBaseline{get;set;}
        [Column("money_retained")] public int MoneyRetained{get;set;}
        [Column("materials_baseline")] public int MaterialsBaseline{get;set;}
        [Column("drugs_baseline")] public int DrugsBaseline{get;set;}
        [Column("medkits_baseline")] public int MedkitsBaseline{get;set;}
        [Column("materials_retained")] public int MaterialsRetained{get;set;}
        [Column("drugs_retained")] public int DrugsRetained{get;set;}
        [Column("medkits_retained")] public int MedkitsRetained{get;set;}
        [Column("blip_before")] public int BlipBefore{get;set;}
        [Column("members_json"),NotNull] public string MembersJson{get;set;}
        [Column("created")] public DateTime Created{get;set;}
        [Column("published")] public bool Published{get;set;}
        [NotColumn] public FractionResourceSnapshot Retained=>new FractionResourceSnapshot(MaterialsRetained,DrugsRetained,MedkitsRetained);
    }
    public static class OrganizationDissolutionStore
    {
        private static long Second(DateTime d)=>d.Ticks/TimeSpan.TicksPerSecond;
        public static bool TryRefund(int create,int office,int stock,int upgrade,bool hasStock,out int refund)
        {
            refund=0;if(create<0||office<0||stock<0||upgrade<0||upgrade>2)return false;
            long amount=create/2L+(upgrade==1||upgrade==2?office/2L:0L)+(hasStock?stock/2L:0L);
            if(amount>int.MaxValue)return false;refund=(int)amount;return true;
        }
        public static bool TryBalance(int cash,ulong earned,int refund,out int cashAfter,out ulong earnedAfter)
        {
            cashAfter=0;earnedAfter=0;if(cash<0||refund<0||(long)cash+refund>int.MaxValue||earned>ulong.MaxValue-(ulong)refund)return false;
            cashAfter=cash+refund;earnedAfter=earned+(ulong)refund;return true;
        }
        public static bool Valid(OrganizationDissolutionQuote q)=>q!=null&&q.Actor>0&&q.OrgId>0&&q.OwnerRank>=0&&q.Founded!=DateTime.MinValue&&q.Joined!=DateTime.MinValue&&
            !string.IsNullOrWhiteSpace(q.Login)&&q.Login.Length<=50&&!string.IsNullOrWhiteSpace(q.Name)&&q.Name.Length<=50&&!string.IsNullOrWhiteSpace(q.OrgName)&&q.OrgName.Length<=30&&
            TryRefund(q.CreatePrice,q.OfficePrice,q.StockPrice,q.OfficeUpgrade,q.Stock,out int refund)&&refund==q.Refund;
        public static bool Same(OrganizationDissolutionQuote a,OrganizationDissolutionQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.OrgId==b.OrgId&&a.OfficeUpgrade==b.OfficeUpgrade&&a.Stock==b.Stock&&a.Open==b.Open&&
            a.CreatePrice==b.CreatePrice&&a.OfficePrice==b.OfficePrice&&a.StockPrice==b.StockPrice&&a.Refund==b.Refund&&a.OwnerRank==b.OwnerRank&&a.Login==b.Login&&a.Name==b.Name&&a.OrgName==b.OrgName&&Second(a.Founded)==Second(b.Founded)&&Second(a.Joined)==Second(b.Joined);
        public static bool ValidMembers(OrganizationDissolutionMember[] members,int org,int owner)=>members!=null&&members.Length>0&&members.All(m=>m!=null&&m.OrgId==org&&m.Uuid>0&&m.Name!=null&&m.Name.Length>0&&m.Name.Length<=50&&m.Rank>=0&&m.DepartmentId>=0&&m.DepartmentRank>=0&&m.Joined!=DateTime.MinValue&&
            OrgVehicleGovSaleStore.JsonEqual(m.Access,m.Access)&&OrgVehicleGovSaleStore.JsonEqual(m.Lock,m.Lock))&&members.Select(m=>m.Uuid).Distinct().Count()==members.Length&&members.Select(m=>m.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==members.Length&&members.Any(m=>m.Uuid==owner);
        public static bool SameMembers(OrganizationDissolutionMember[] a,OrganizationDissolutionMember[] b)=>a!=null&&b!=null&&a.Length==b.Length&&a.OrderBy(m=>m.Uuid).Zip(b.OrderBy(m=>m.Uuid),(x,y)=>x.Uuid==y.Uuid&&x.OrgId==y.OrgId&&x.Name==y.Name&&x.Rank==y.Rank&&
            x.DepartmentId==y.DepartmentId&&x.DepartmentRank==y.DepartmentRank&&Second(x.Joined)==Second(y.Joined)&&OrgVehicleGovSaleStore.JsonEqual(x.Access,y.Access)&&OrgVehicleGovSaleStore.JsonEqual(x.Lock,y.Lock)).All(x=>x);
        public static OrganizationDissolutionMember[] ReadMembers(ServerBD db,int org)
        {
            if(db==null||org<=0)return null;var rows=db.Orgranks.Where(m=>m.Id==org).ToArray();
            if(rows.Any(m=>!m.Rank.HasValue||!m.DepartmentId.HasValue||!m.DepartmentRank.HasValue||!m.Date.HasValue))return null;
            return rows.Select(m=>new OrganizationDissolutionMember{Uuid=m.Uuid,OrgId=org,Name=m.Name,Rank=m.Rank.Value,DepartmentId=m.DepartmentId.Value,DepartmentRank=m.DepartmentRank.Value,Joined=m.Date.Value,Access=m.Access,Lock=m.@lock}).OrderBy(m=>m.Uuid).ToArray();
        }
        public static bool HasPending(ServerBD db,int actor,int org=0)=>db==null||db.GetTable<OrganizationDissolutionReceipt>().Any(r=>!r.Published&&(r.Actor==actor||org>0&&r.OrgId==org));
        public static bool PendingOther(ServerBD db,int actor,int org)=>db==null||db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.OrgId==org))||db.GetTable<OrganizationResourceReceipt>().Any(r=>!r.Published&&(r.Actor==actor||r.OrgId==org))||OrganizationCreationStore.HasPending(db,actor,org)||db.Execute<int>("SELECT (SELECT COUNT(*) FROM organization_fleet_receipts WHERE published=0 AND (actor=@actor OR org_id=@org))+(SELECT COUNT(*) FROM organization_upgrade_receipts WHERE published=0 AND (actor=@actor OR org_id=@org))+(SELECT COUNT(*) FROM organization_option_receipts WHERE published=0 AND (actor=@actor OR org_id=@org))+(SELECT COUNT(*) FROM organization_leader_receipts WHERE published=0 AND (actor=@actor OR target=@actor OR org_id=@org))",new DataParameter("actor",actor),new DataParameter("org",org))!=0;
        public static OrganizationDissolutionReceipt Dissolve(ServerBD db,OrganizationDissolutionSnapshot s,Guid operation,DateTime now)
        {
            var q=s?.Quote;if(db==null||!Valid(q)||operation==Guid.Empty||!TryBalance(s.Cash,s.Earned,q.Refund,out int cashAfter,out ulong earnedAfter)||!s.ResourceBaseline.Valid||!s.ResourceRetained.Valid||
                !ValidMembers(s.Members,q.OrgId,q.Actor))return null;
            var owner=s.Members.Single(m=>m.Uuid==q.Actor);if(owner.Name!=q.Name||owner.Rank!=q.OwnerRank||Second(owner.Joined)!=Second(q.Joined))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var actor=chars.Single();ulong dbEarned=actor.Earnedmoney??0;
            if(actor.Firstname+"_"+actor.Lastname!=q.Name||actor.Money!=s.Cash||dbEarned>s.Earned||(actor.Demorgan??0)>0||db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Actor||r.Second==q.Actor)))return null;
            string token=operation.ToString("N");if(db.GetTable<OrganizationDissolutionReceipt>().Any(r=>r.Operation==token)||HasPending(db,q.Actor,q.OrgId)||PendingOther(db,q.Actor,q.OrgId))return null;
            var orgs=db.Organizations.Where(o=>o.Organization==q.OrgId);if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return null;
            var org=orgs.Single();if(org.Status!=1||org.OwnerUUID!=q.Actor||org.Name!=q.OrgName||org.OfficeUP!=q.OfficeUpgrade||org.Stock!=(q.Stock?1:0)||org.IsOpen!=(q.Open?1:0)||!org.Date.HasValue||Second(org.Date.Value)!=Second(q.Founded)||
                org.BlipID!=s.BlipId||org.Money!=s.MoneyBaseline||org.Mats!=s.ResourceBaseline.Materials||org.Drugs!=s.ResourceBaseline.Drugs||org.MedKits!=s.ResourceBaseline.Medkits||db.Orgvehicles.Any(v=>v.Organization==q.OrgId))return null;
            // No PK in legacy orgranks. Lock/check exactly every row of this organization;
            // remove only captured identities, never a global deletion by UUID.
            var members=db.Orgranks.Where(m=>m.Id==q.OrgId);
            if(members.Set(m=>m.Rank,m=>m.Rank).Update()!=s.Members.Length)return null;
            var actual=ReadMembers(db,q.OrgId);if(!ValidMembers(actual,q.OrgId,q.Actor)||!SameMembers(s.Members,actual)||db.Orgranks.Count(m=>m.Uuid==q.Actor)!=1)return null;
            foreach(var member in actual)
                if(db.Orgranks.Where(m=>m.Id==q.OrgId&&m.Uuid==member.Uuid&&m.Name==member.Name&&m.Date==member.Joined&&m.Rank==member.Rank&&m.DepartmentId==member.DepartmentId&&m.DepartmentRank==member.DepartmentRank).Delete()!=1)
                    throw new InvalidOperationException("Family exact member removal failed.");
            if(db.Orgranks.Any(m=>m.Id==q.OrgId)||db.Orgvehicles.Any(v=>v.Organization==q.OrgId)||
                orgs.Where(o=>o.Status==1&&o.OwnerUUID==q.Actor&&o.Money==s.MoneyBaseline&&o.Mats==s.ResourceBaseline.Materials&&o.Drugs==s.ResourceBaseline.Drugs&&o.MedKits==s.ResourceBaseline.Medkits)
                    .Set(o=>o.Status,(sbyte?)0).Set(o=>o.BlipID,-1).Set(o=>o.Money,s.MoneyRetained).Set(o=>o.Mats,s.ResourceRetained.Materials).Set(o=>o.Drugs,s.ResourceRetained.Drugs).Set(o=>o.MedKits,s.ResourceRetained.Medkits).Update()!=1||
                chars.Where(c=>c.Money==s.Cash&&(c.Earnedmoney??0UL)==dbEarned).Set(c=>c.Money,cashAfter).Set(c=>c.Earnedmoney,earnedAfter).Update()!=1)throw new InvalidOperationException("Family dissolution exact state changed.");
            var r=new OrganizationDissolutionReceipt{Operation=token,Actor=q.Actor,Login=login,Name=q.Name,OrgId=q.OrgId,OrgName=q.OrgName,Founded=org.Date.Value,OfficeUpgrade=q.OfficeUpgrade,Stock=q.Stock,Open=q.Open,CreatePrice=q.CreatePrice,OfficePrice=q.OfficePrice,StockPrice=q.StockPrice,Refund=q.Refund,
                CashBefore=s.Cash,CashAfter=cashAfter,EarnedBefore=s.Earned,EarnedDbBefore=dbEarned,EarnedAfter=earnedAfter,MoneyBaseline=s.MoneyBaseline,MoneyRetained=s.MoneyRetained,MaterialsBaseline=s.ResourceBaseline.Materials,DrugsBaseline=s.ResourceBaseline.Drugs,MedkitsBaseline=s.ResourceBaseline.Medkits,
                MaterialsRetained=s.ResourceRetained.Materials,DrugsRetained=s.ResourceRetained.Drugs,MedkitsRetained=s.ResourceRetained.Medkits,BlipBefore=s.BlipId,MembersJson=JsonSerializer.Serialize(actual),Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Family dissolution receipt failed.");
            tx.Commit();return r;
        }
        public static OrganizationDissolutionMember[] ReceiptMembers(OrganizationDissolutionReceipt r)
        {
            if(r?.MembersJson==null)return null;
            try{var members=JsonSerializer.Deserialize<OrganizationDissolutionMember[]>(r.MembersJson);return ValidMembers(members,r.OrgId,r.Actor)?members:null;}catch(JsonException){return null;}
        }
        public static bool MarkPublished(ServerBD db,OrganizationDissolutionReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationDissolutionReceipt>().Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&x.OrgName==r.OrgName&&x.Founded==r.Founded&&
            x.OfficeUpgrade==r.OfficeUpgrade&&x.Stock==r.Stock&&x.Open==r.Open&&x.CreatePrice==r.CreatePrice&&x.OfficePrice==r.OfficePrice&&x.StockPrice==r.StockPrice&&x.Refund==r.Refund&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.EarnedBefore==r.EarnedBefore&&x.EarnedDbBefore==r.EarnedDbBefore&&x.EarnedAfter==r.EarnedAfter&&
            x.MoneyBaseline==r.MoneyBaseline&&x.MoneyRetained==r.MoneyRetained&&x.MaterialsBaseline==r.MaterialsBaseline&&x.DrugsBaseline==r.DrugsBaseline&&x.MedkitsBaseline==r.MedkitsBaseline&&x.MaterialsRetained==r.MaterialsRetained&&x.DrugsRetained==r.DrugsRetained&&x.MedkitsRetained==r.MedkitsRetained&&
            x.BlipBefore==r.BlipBefore&&x.MembersJson==r.MembersJson&&x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        public static bool Reconcile(ServerBD db,OrganizationDissolutionReceipt r)
        {
            if(db==null||r==null||r.Published||ReceiptMembers(r)==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(c=>c.Uuid==r.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var actor=chars.Single();if(actor.Firstname+"_"+actor.Lastname!=r.Name||actor.Money!=r.CashAfter||(actor.Earnedmoney??0)!=r.EarnedAfter)return false;
            var orgs=db.Organizations.Where(o=>o.Organization==r.OrgId);if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return false;
            var org=orgs.Single();if(org.Status!=0||org.OwnerUUID!=r.Actor||org.Name!=r.OrgName||org.Date!=r.Founded||org.OfficeUP!=r.OfficeUpgrade||org.Stock!=(r.Stock?1:0)||org.IsOpen!=(r.Open?1:0)||org.BlipID!=-1||org.Money!=r.MoneyRetained||
                org.Mats!=r.MaterialsRetained||org.Drugs!=r.DrugsRetained||org.MedKits!=r.MedkitsRetained||db.Orgranks.Any(m=>m.Id==r.OrgId)||db.Orgvehicles.Any(v=>v.Organization==r.OrgId)||!MarkPublished(db,r))return false;
            tx.Commit();return true;
        }
    }
}
