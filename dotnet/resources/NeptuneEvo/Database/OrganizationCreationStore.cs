using System;
using System.Collections.Generic;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public sealed class OrganizationCreationQuote
    {
        public int Actor,Price,AdminLevel,Warns,DimensionBase;
        public string Login,Name;
        internal OrganizationCreationQuote Copy()=>(OrganizationCreationQuote)MemberwiseClone();
    }
    public sealed class OrganizationCreationIntent
    {
        private readonly OrganizationCreationQuote quote;
        private readonly object player,account,character,session,ped,shape;
        public Guid Token{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public OrganizationCreationQuote Quote=>quote.Copy();
        internal OrganizationCreationIntent(OrganizationCreationQuote q,object p,object a,object c,object s,object n,object x,DateTime now)
        {quote=q.Copy();player=p;account=a;character=c;session=s;ped=n;shape=x;Expires=now.AddMinutes(2);}
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(OrganizationCreationQuote q,object p,object a,object c,object s,object n,object x,DateTime now)=>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(ped,n)&&ReferenceEquals(shape,x)&&OrganizationCreationStore.Same(quote,q);
    }
    public sealed class OrganizationCreationIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,OrganizationCreationIntent> entries=new Dictionary<int,OrganizationCreationIntent>();
        public OrganizationCreationIntent Issue(OrganizationCreationQuote q,object p,object a,object c,object s,object n,object x,DateTime now)
        {
            if(!OrganizationCreationStore.Valid(q)||p==null||a==null||c==null||s==null||n==null||x==null)return null;
            lock(gate){foreach(var k in entries.Where(e=>e.Value.Expires<=now).Select(e=>e.Key).ToArray())entries.Remove(k);var i=new OrganizationCreationIntent(q,p,a,c,s,n,x,now);entries[q.Actor]=i;return i;}
        }
        public OrganizationCreationIntent Take(int actor,Guid token,object p,object a,object c,object s,DateTime now)
        {lock(gate){if(!entries.TryGetValue(actor,out var i)||i.Token!=token||!i.Actor(p,a,c,s))return null;entries.Remove(actor);return now<i.Expires?i:null;}}
        public void Cancel(int actor,object p,object a,object c,object s,Guid? token=null)
        {lock(gate)if(entries.TryGetValue(actor,out var i)&&i.Actor(p,a,c,s)&&(!token.HasValue||i.Token==token))entries.Remove(actor);}
    }
    public sealed class OrganizationCreationSnapshot
    {
        public OrganizationCreationQuote Quote;
        public string OrganizationName,Ranks;
        public bool Crime;
        public int Cash;
    }
    [Table("organization_creation_receipts")]
    public sealed class OrganizationCreationReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("actor_login"),NotNull] public string Login{get;set;}
        [Column("actor_name"),NotNull] public string Name{get;set;}
        [Column("org_id")] public int OrgId{get;set;}
        [Column("org_name"),NotNull] public string OrganizationName{get;set;}
        [Column("crime")] public bool Crime{get;set;}
        [Column("price")] public int Price{get;set;}
        [Column("cash_before")] public int CashBefore{get;set;}
        [Column("cash_after")] public int CashAfter{get;set;}
        [Column("admin_level")] public int AdminLevel{get;set;}
        [Column("warns")] public int Warns{get;set;}
        [Column("dimension_base")] public int DimensionBase{get;set;}
        [Column("ranks"),NotNull] public string Ranks{get;set;}
        [Column("founded")] public DateTime Founded{get;set;}
        [Column("published")] public bool Published{get;set;}
    }
    public static class OrganizationCreationStore
    {
        public static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length>=3&&name.Length<=30&&name.All(ch=>ch>='A'&&ch<='Z'||ch>='a'&&ch<='z'||ch>='А'&&ch<='Я'||ch>='а'&&ch<='я'||ch>='0'&&ch<='9'||ch=='_'||ch=='-'||ch=='.'||ch==' ');
        public static bool TryPrice(int price,int cash,out int after)
        {after=0;if(price<0||cash<0||price>cash)return false;after=cash-price;return true;}
        public static bool Valid(OrganizationCreationQuote q)=>q!=null&&q.Actor>0&&q.Price>=0&&q.AdminLevel>=0&&q.AdminLevel!=1&&q.Warns==0&&q.DimensionBase>0&&
            !string.IsNullOrWhiteSpace(q.Login)&&q.Login.Length<=50&&!string.IsNullOrWhiteSpace(q.Name)&&q.Name.Length<=50;
        public static bool Same(OrganizationCreationQuote a,OrganizationCreationQuote b)=>Valid(a)&&Valid(b)&&a.Actor==b.Actor&&a.Login==b.Login&&a.Name==b.Name&&a.Price==b.Price&&a.AdminLevel==b.AdminLevel&&a.Warns==b.Warns&&a.DimensionBase==b.DimensionBase;
        public static bool HasPending(ServerBD db,int actor,int org=0)=>db==null||db.GetTable<OrganizationCreationReceipt>().Any(r=>!r.Published&&(r.Actor==actor||org>0&&r.OrgId==org));
        // A single durable mutex is intentional: existing names use a DB collation
        // and legacy inactive names remain reusable; no destructive unique index.
        private static bool LockCreationNames(ServerBD db)=>db.Execute("UPDATE organization_creation_mutex SET id=id WHERE id=1")==1;
        private static bool ActiveNameExists(ServerBD db,string name)
        {string canonical=name.Trim().ToLowerInvariant();return db.Organizations.Any(o=>o.Status.HasValue&&o.Status.Value!=0&&o.Name!=null&&o.Name.Trim().ToLower()==canonical);}
        public static OrganizationCreationReceipt Create(ServerBD db,OrganizationCreationSnapshot s,Guid operation,DateTime now)
        {
            var q=s?.Quote;
            if(db==null||!Valid(q)||operation==Guid.Empty||!ValidName(s.OrganizationName)||!TryPrice(q.Price,s.Cash,out int after)||!OrgVehicleGovSaleStore.RankSnapshotMatches("-1",s.Ranks))return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,q.Login);if(login==null)return null;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),q.Actor))return null;
            var chars=db.Characters.Where(c=>c.Uuid==q.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return null;
            var actor=chars.Single();if(actor.Firstname+"_"+actor.Lastname!=q.Name||actor.Money!=s.Cash||(actor.Demorgan??0)>0||(actor.Adminlvl??0)!=q.AdminLevel||(actor.Warns??0)!=q.Warns||
                db.GetTable<InventoryTradeRow>().Any(r=>r.State==0&&(r.First==q.Actor||r.Second==q.Actor)))return null;
            if(!LockCreationNames(db))return null;
            string token=operation.ToString("N");
            if(db.GetTable<OrganizationCreationReceipt>().Any(r=>r.Operation==token)||HasPending(db,q.Actor)||OrganizationDissolutionStore.HasPending(db,q.Actor)||db.Orgranks.Any(m=>m.Uuid==q.Actor||m.Name==q.Name)||
                db.Organizations.Any(o=>o.OwnerUUID==q.Actor&&o.Status.HasValue&&o.Status.Value!=0)||ActiveNameExists(db,s.OrganizationName)||
                db.GetTable<OrganizationCashReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||db.GetTable<OrganizationResourceReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor)||
                db.GetTable<FactionStockMoneyReceipt>().Any(r=>!r.Published&&r.Actor==q.Actor))return null;
            var founded=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond));
            int id=db.InsertWithInt32Identity(new global::Database.Organizations{OwnerUUID=q.Actor,Name=s.OrganizationName,OfficeUP=0,Customs=0,Stock=0,CrimeOptions=(sbyte)(s.Crime?1:0),
                PistolScheme=0,PistolMk2Scheme=0,Pistol50Scheme=0,HeavyPistolScheme=0,PumpShotgunScheme=0,DoubleBarrelShotgunScheme=0,SawnOffShotgunScheme=0,MiniSMGScheme=0,SMGMk2Scheme=0,
                MachinePistolScheme=0,MicroSMGScheme=0,CompactRifleScheme=0,CombatPDWScheme=0,AssaultRifleScheme=0,ArmorScheme=0,Drugs=0,Mats=0,MedKits=0,Money=0,Weapons="[]",IsOpen=0,Status=1,
                BlipID=-1,BlipColor=0,BlipXYZ="{\"x\":0,\"y\":0,\"z\":0}",Ranks=s.Ranks,Departments="{}",Discord="",Salary=0,Color="{}",Date=founded,Slogan="",AttackingCount="{}",ProtectingCount="{}"});
            if(id<=0||id>int.MaxValue-q.DimensionBase)throw new InvalidOperationException("Family identity/dimension invalid.");
            if(db.Insert(new Orgranks{Uuid=q.Actor,Name=q.Name,Id=id,Rank=2,DepartmentId=0,DepartmentRank=0,Avatar="",Access="[]",@lock="[]",Date=founded,LastLoginDate=founded,Score=0,Time="{}",Tasks="[]"})!=1||
                chars.Where(c=>c.Money==s.Cash).Set(c=>c.Money,after).Update()!=1)throw new InvalidOperationException("Family membership or cash changed.");
            var r=new OrganizationCreationReceipt{Operation=token,Actor=q.Actor,Login=login,Name=q.Name,OrgId=id,OrganizationName=s.OrganizationName,Crime=s.Crime,Price=q.Price,CashBefore=s.Cash,CashAfter=after,AdminLevel=q.AdminLevel,Warns=q.Warns,DimensionBase=q.DimensionBase,Ranks=s.Ranks,Founded=founded};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Family creation receipt failed.");
            tx.Commit();return r;
        }
        public static bool MarkPublished(ServerBD db,OrganizationCreationReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<OrganizationCreationReceipt>().Where(x=>x.Operation==r.Operation&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.OrgId==r.OrgId&&
            x.OrganizationName==r.OrganizationName&&x.Crime==r.Crime&&x.Price==r.Price&&x.CashBefore==r.CashBefore&&x.CashAfter==r.CashAfter&&x.AdminLevel==r.AdminLevel&&x.Warns==r.Warns&&x.DimensionBase==r.DimensionBase&&x.Ranks==r.Ranks&&x.Founded==r.Founded&&!x.Published).Set(x=>x.Published,true).Update()==1;
        public static bool Reconcile(ServerBD db,OrganizationCreationReceipt r)
        {
            if(db==null||r==null||r.Published)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            string login=PurchaseStore.ExactAccount(db,r.Login);if(login!=r.Login)return false;
            var accounts=db.Accounts.Where(a=>a.Login==login);if(accounts.Set(a=>a.Viplvl,a=>a.Viplvl).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
            var chars=db.Characters.Where(c=>c.Uuid==r.Actor&&!c.IsDelete);if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var actor=chars.Single();if(actor.Firstname+"_"+actor.Lastname!=r.Name||actor.Money!=r.CashAfter)return false;
            var orgs=db.Organizations.Where(o=>o.Organization==r.OrgId);if(orgs.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1)return false;
            var org=orgs.Single();if(org.OwnerUUID!=r.Actor||org.Name!=r.OrganizationName||org.Status!=1||org.OfficeUP!=0||org.Customs!=0||org.Stock!=0||org.CrimeOptions!=(r.Crime?1:0)||org.Money!=0||org.Mats!=0||org.Drugs!=0||org.MedKits!=0||org.IsOpen!=0||
                org.Date!=r.Founded||!OrgVehicleGovSaleStore.JsonEqual(org.Ranks,r.Ranks)||org.Departments!="{}"||org.Weapons!="[]"||org.PistolScheme!=0||org.PistolMk2Scheme!=0||org.Pistol50Scheme!=0||org.HeavyPistolScheme!=0||org.PumpShotgunScheme!=0||
                org.DoubleBarrelShotgunScheme!=0||org.SawnOffShotgunScheme!=0||org.MiniSMGScheme!=0||org.SMGMk2Scheme!=0||org.MachinePistolScheme!=0||org.MicroSMGScheme!=0||org.CompactRifleScheme!=0||org.CombatPDWScheme!=0||org.AssaultRifleScheme!=0||org.ArmorScheme!=0||
                org.BlipID!=-1||org.BlipColor!=0||!OrgVehicleGovSaleStore.JsonEqual(org.BlipXYZ,"{\"x\":0,\"y\":0,\"z\":0}")||org.Discord!=""||org.Salary!=0||org.Color!="{}"||org.Slogan!=""||org.AttackingCount!="{}"||org.ProtectingCount!="{}"||db.Organizations.Count(o=>o.OwnerUUID==r.Actor&&o.Status.HasValue&&o.Status.Value!=0)!=1)return false;
            var members=db.Orgranks.Where(m=>m.Uuid==r.Actor);if(members.Set(m=>m.Rank,m=>m.Rank).Update()!=1)return false;
            var member=members.Single();if(member.Name!=r.Name||member.Id!=r.OrgId||member.Rank!=2||member.DepartmentId!=0||member.DepartmentRank!=0||member.Date!=r.Founded||member.LastLoginDate!=r.Founded||member.Avatar!=""||member.Score!=0||member.Access!="[]"||member.@lock!="[]"||member.Time!="{}"||member.Tasks!="[]"||db.Orgranks.Count(m=>m.Id==r.OrgId)!=1)return false;
            if(!MarkPublished(db,r))return false;tx.Commit();return true;
        }
    }
}
