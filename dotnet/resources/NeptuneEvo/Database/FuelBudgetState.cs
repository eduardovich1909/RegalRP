using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum FuelBudgetStatus { Applied,Rejected,ReloadRequired }
    public readonly struct FuelBudgetSnapshot:IEquatable<FuelBudgetSnapshot>
    {
        public readonly int Limit,Left,DayKey;
        public FuelBudgetSnapshot(int limit,int left,int dayKey){Limit=limit;Left=left;DayKey=dayKey;}
        public bool Valid=>Limit>=0&&Left>=0&&Left<=Limit&&(DayKey==0||FuelBudgetStore.ValidDay(DayKey));
        public bool Equals(FuelBudgetSnapshot other)=>Limit==other.Limit&&Left==other.Left&&DayKey==other.DayKey;
        public override bool Equals(object obj)=>obj is FuelBudgetSnapshot s&&Equals(s);
        public override int GetHashCode()=>HashCode.Combine(Limit,Left,DayKey);
        public static bool operator ==(FuelBudgetSnapshot a,FuelBudgetSnapshot b)=>a.Equals(b);
        public static bool operator !=(FuelBudgetSnapshot a,FuelBudgetSnapshot b)=>!a.Equals(b);
    }
    public sealed class FuelBudgetState
    {
        private readonly object gate=new object();
        private FuelBudgetSnapshot current;
        private bool initialized,frozen;
        public FuelBudgetSnapshot Current{get{lock(gate)return current;}}
        public int Limit=>Current.Limit;
        public int Left=>Current.Left;
        public bool Frozen{get{lock(gate)return frozen;}}
        public bool IsQuiet
        {
            get
            {
                if(Monitor.IsEntered(gate)||!Monitor.TryEnter(gate))return false;
                try{return initialized&&!frozen;}finally{Monitor.Exit(gate);}
            }
        }
        public bool Initialize(FuelBudgetSnapshot snapshot)
        {
            lock(gate){if(initialized||frozen||!snapshot.Valid)return false;current=snapshot;initialized=true;return true;}
        }
        public Lease TryAcquire(int timeout=0)
        {
            if(timeout<0||timeout>5000||!Monitor.TryEnter(gate,timeout))return null;
            if(!initialized||frozen){Monitor.Exit(gate);return null;}
            return new Lease(this);
        }
        public sealed class Lease:IDisposable
        {
            private FuelBudgetState owner;
            internal Lease(FuelBudgetState state){owner=state;}
            private bool Held=>owner!=null&&Monitor.IsEntered(owner.gate)&&!owner.frozen&&owner.initialized;
            public FuelBudgetSnapshot Current=>Held?owner.current:throw new InvalidOperationException("Fuel budget lease not writable.");
            public bool PublishCommitted(FuelBudgetSnapshot expected,FuelBudgetSnapshot confirmed)
            {
                if(!Held||owner.current!=expected||!confirmed.Valid||confirmed.DayKey<expected.DayKey)return false;
                owner.current=confirmed;return true;
            }
            public void Freeze(){if(owner!=null&&Monitor.IsEntered(owner.gate))owner.frozen=true;}
            public void Dispose(){if(owner==null)return;if(!Monitor.IsEntered(owner.gate))throw new SynchronizationLockException();var old=owner;owner=null;Monitor.Exit(old.gate);}
        }
    }
    public sealed class FuelAuthoritySnapshot
    {
        public int Uuid,FractionId,Rank,DepartmentId,DepartmentRank;
        public string Login,Name,Access,Lock,RankAccess,Departments;
        public DateTime Joined;
    }
    [Table("fraction_fuel_budget_days")]
    public sealed class FuelBudgetDayRow
    {
        [Column("fraction_id"),PrimaryKey,NotNull] public int FractionId{get;set;}
        [Column("day_key")] public int DayKey{get;set;}
    }
    public static class FuelBudgetStore
    {
        public static bool IsGovernment(int id)=>id==6||id==7||id==8||id==9||id==14||id==15||id==18;
        public static int DayKey(DateTime date)=>date.Year*10000+date.Month*100+date.Day;
        internal static bool ValidDay(int day)
        {
            int y=day/10000,m=day/100%100,d=day%100;
            return y>=1&&y<=9999&&m>=1&&m<=12&&d>=1&&d<=DateTime.DaysInMonth(y,m);
        }
        public static bool TryForDay(FuelBudgetSnapshot expected,int today,out FuelBudgetSnapshot current)
        {
            current=default;
            if(!expected.Valid||!ValidDay(today)||expected.DayKey>today)return false;
            current=new FuelBudgetSnapshot(expected.Limit,expected.DayKey!=0&&expected.DayKey<today?expected.Limit:expected.Left,today);
            return true;
        }
        public static FuelBudgetSnapshot? Read(ServerBD db,int id)
        {
            if(db==null||!IsGovernment(id))return null;
            var rows=db.Fractions.Where(f=>f.Id==id).ToArray();
            var days=db.GetTable<FuelBudgetDayRow>().Where(d=>d.FractionId==id).ToArray();
            if(rows.Length!=1||days.Length!=1)return null;
            var s=new FuelBudgetSnapshot(rows[0].Fuellimit,rows[0].Fuelleft,days[0].DayKey);
            return s.Valid?s:(FuelBudgetSnapshot?)null;
        }
        internal static bool LockExpected(ServerBD db,int id,FuelBudgetSnapshot expected)
        {
            if(!IsGovernment(id)||!expected.Valid)return false;
            var rows=db.Fractions.Where(f=>f.Id==id);
            var days=db.GetTable<FuelBudgetDayRow>().Where(d=>d.FractionId==id);
            return rows.Set(f=>f.Id,f=>f.Id).Update()==1&&days.Set(d=>d.DayKey,d=>d.DayKey).Update()==1&&Read(db,id)==expected;
        }
        internal static bool WriteLocked(ServerBD db,int id,FuelBudgetSnapshot expected,FuelBudgetSnapshot next)
        {
            if(!next.Valid||next.DayKey<expected.DayKey)return false;
            return db.Fractions.Where(f=>f.Id==id&&f.Fuellimit==expected.Limit&&f.Fuelleft==expected.Left)
                .Set(f=>f.Fuellimit,next.Limit).Set(f=>f.Fuelleft,next.Left).Update()==1&&
                db.GetTable<FuelBudgetDayRow>().Where(d=>d.FractionId==id&&d.DayKey==expected.DayKey).Set(d=>d.DayKey,next.DayKey).Update()==1;
        }
        public static FuelBudgetStatus EnsureDay(ServerBD db,int id,FuelBudgetSnapshot expected,int today,out FuelBudgetSnapshot next)
        {
            next=default;if(db==null||!IsGovernment(id)||!TryForDay(expected,today,out var n))return FuelBudgetStatus.Rejected;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockExpected(db,id,expected))return FuelBudgetStatus.ReloadRequired;
            if(!WriteLocked(db,id,expected,n))throw new InvalidOperationException("Fuel budget day update changed.");
            tx.Commit();next=n;return FuelBudgetStatus.Applied;
        }
        private static bool JsonKind(string raw,JsonValueKind kind)
        {
            if(!OrgVehicleGovSaleStore.JsonEqual(raw,raw))return false;
            try{using var d=JsonDocument.Parse(raw);return d.RootElement.ValueKind==kind;}catch(JsonException){return false;}catch(ArgumentNullException){return false;}
        }
        public static bool ValidAuthority(FuelAuthoritySnapshot a)=>ValidFactionAuthority(a)&&IsGovernment(a.FractionId);
        internal static bool ValidFactionAuthority(FuelAuthoritySnapshot a)=>a!=null&&a.Uuid>0&&a.FractionId>=1&&a.FractionId<=18&&a.Rank>=0&&a.Rank<=byte.MaxValue&&a.DepartmentId>=0&&a.DepartmentRank>=0&&
            !string.IsNullOrWhiteSpace(a.Login)&&!string.IsNullOrWhiteSpace(a.Name)&&a.Joined!=DateTime.MinValue&&
            JsonKind(a.Access,JsonValueKind.Array)&&JsonKind(a.Lock,JsonValueKind.Array)&&JsonKind(a.Departments,JsonValueKind.Object)&&
            PaidLicenseStore.RankMap(a.RankAccess)?.ContainsKey(a.Rank)==true;
        private static long Second(DateTime d)=>d.Ticks/TimeSpan.TicksPerSecond;
        public static bool SameAuthority(FuelAuthoritySnapshot a,FuelAuthoritySnapshot b)=>ValidAuthority(a)&&ValidAuthority(b)&&SameFactionAuthority(a,b);
        internal static bool SameFactionAuthority(FuelAuthoritySnapshot a,FuelAuthoritySnapshot b)=>ValidFactionAuthority(a)&&ValidFactionAuthority(b)&&
            a.Uuid==b.Uuid&&a.FractionId==b.FractionId&&a.Rank==b.Rank&&a.DepartmentId==b.DepartmentId&&a.DepartmentRank==b.DepartmentRank&&a.Login==b.Login&&a.Name==b.Name&&Second(a.Joined)==Second(b.Joined)&&
            OrgVehicleGovSaleStore.JsonEqual(a.Access,b.Access)&&OrgVehicleGovSaleStore.JsonEqual(a.Lock,b.Lock)&&OrgVehicleGovSaleStore.JsonEqual(a.RankAccess,b.RankAccess)&&OrgVehicleGovSaleStore.JsonEqual(a.Departments,b.Departments);
        internal static bool LockAuthority(ServerBD db,FuelAuthoritySnapshot a,bool leader)=>ValidAuthority(a)&&(!leader||a.FractionId==6)&&LockFactionAuthority(db,a,leader);
        internal static bool LockFactionAuthority(ServerBD db,FuelAuthoritySnapshot a,bool leader=false)
        {
            if(!ValidFactionAuthority(a))return false;
            var exact=PurchaseStore.ExactAccount(db,a.Login);
            if(exact==null)return false;
            var acc=db.Accounts.Where(x=>x.Login==exact);
            if(acc.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!CompensationStore.Owns(acc.Single(),a.Uuid))return false;
            var chars=db.Characters.Where(c=>c.Uuid==a.Uuid&&!c.IsDelete);
            if(chars.Set(c=>c.Uuid,c=>c.Uuid).Update()!=1)return false;
            var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=a.Name||(c.Demorgan??0)>0)return false;
            var members=FractionMembershipStore.Read(db,a.Uuid,a.Name);
            if(members.Length!=1)return false;
            var m=members[0];
            if(m.Uuid!=a.Uuid||m.Name!=a.Name||m.Id!=a.FractionId||m.Rank!=a.Rank||m.DepartmentId!=a.DepartmentId||m.DepartmentRank!=a.DepartmentRank||Second(m.Date)!=Second(a.Joined)||
                !OrgVehicleGovSaleStore.JsonEqual(m.Access,a.Access)||!OrgVehicleGovSaleStore.JsonEqual(m.@lock,a.Lock)||!FractionMembershipStore.LockExact(db,a.Uuid,a.Name,m,false))return false;
            var faction=db.Fractions.Where(f=>f.Id==a.FractionId);
            if(faction.Set(f=>f.Id,f=>f.Id).Update()!=1||!OrgVehicleGovSaleStore.JsonEqual(faction.Single().Departments,a.Departments))return false;
            var expected=PaidLicenseStore.RankMap(a.RankAccess);
            var ranks=db.Fractionranks.Where(r=>r.Fraction==a.FractionId);
            if(expected==null||ranks.Set(r=>r.Access,r=>r.Access).Update()!=expected.Count)return false;
            var actual=ranks.ToArray();
            return actual.Length==expected.Count&&actual.All(r=>r.Rank.HasValue)&&actual.Select(r=>r.Rank.Value).Distinct().Count()==actual.Length&&
                actual.All(r=>expected.TryGetValue(r.Rank.Value,out string access)&&OrgVehicleGovSaleStore.JsonEqual(access,r.Access))&&(!leader||a.Rank==actual.Max(r=>r.Rank.Value));
        }
        public static FuelBudgetStatus ChangeLimit(ServerBD db,FuelAuthoritySnapshot authority,int targetId,FuelBudgetSnapshot expected,int today,int newLimit,out FuelBudgetSnapshot next)
        {
            next=default;if(db==null||newLimit<=0||!IsGovernment(targetId)||!TryForDay(expected,today,out var n))return FuelBudgetStatus.Rejected;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockAuthority(db,authority,true))return FuelBudgetStatus.Rejected;
            if(!LockExpected(db,targetId,expected))return FuelBudgetStatus.ReloadRequired;
            var updated=new FuelBudgetSnapshot(newLimit,Math.Min(n.Left,newLimit),today);
            if(!WriteLocked(db,targetId,expected,updated))throw new InvalidOperationException("Fuel limit update changed.");
            tx.Commit();next=updated;return FuelBudgetStatus.Applied;
        }
    }
    public sealed class FuelLimitIntent
    {
        private readonly FuelAuthoritySnapshot authority;
        private readonly object actor,account,character,session,member,faction,target;
        public Guid Token{get;}=Guid.NewGuid();
        public int TargetId{get;}
        public FuelBudgetSnapshot Expected{get;}
        public DateTime Expires{get;}
        internal static FuelAuthoritySnapshot Copy(FuelAuthoritySnapshot a)=>new FuelAuthoritySnapshot{
            Uuid=a.Uuid,Login=a.Login,Name=a.Name,FractionId=a.FractionId,Rank=a.Rank,DepartmentId=a.DepartmentId,DepartmentRank=a.DepartmentRank,
            Access=a.Access,Lock=a.Lock,RankAccess=a.RankAccess,Departments=a.Departments,Joined=a.Joined};
        public FuelAuthoritySnapshot Authority=>Copy(authority);
        internal FuelLimitIntent(FuelAuthoritySnapshot a,int id,FuelBudgetSnapshot expected,object actor,object account,object character,object session,object member,object faction,object target,DateTime now)
        {
            authority=Copy(a);TargetId=id;Expected=expected;this.actor=actor;this.account=account;this.character=character;this.session=session;
            this.member=member;this.faction=faction;this.target=target;Expires=now.AddMinutes(2);
        }
        internal bool Actor(object p,object a,object c,object s)=>ReferenceEquals(actor,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        public bool Matches(FuelAuthoritySnapshot a,FuelBudgetSnapshot expected,object p,object acc,object c,object s,object m,object f,object t,DateTime now)=>
            now<Expires&&Actor(p,acc,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(faction,f)&&ReferenceEquals(target,t)&&
            Expected==expected&&FuelBudgetStore.SameAuthority(authority,a);
    }
    public sealed class FuelLimitIntentStore
    {
        private readonly object gate=new object();
        private readonly Dictionary<int,FuelLimitIntent> pending=new Dictionary<int,FuelLimitIntent>();
        public FuelLimitIntent Issue(FuelAuthoritySnapshot a,int id,FuelBudgetSnapshot expected,object actor,object account,object character,object session,object member,object faction,object target,DateTime now)
        {
            if(!FuelBudgetStore.ValidAuthority(a)||a.FractionId!=6||id==18||!FuelBudgetStore.IsGovernment(id)||!expected.Valid||
                PaidLicenseStore.RankMap(a.RankAccess).Keys.Max()!=a.Rank||actor==null||account==null||character==null||session==null||member==null||faction==null||target==null)return null;
            lock(gate)
            {
                foreach(var k in pending.Where(x=>x.Value.Expires<=now).Select(x=>x.Key).ToList())pending.Remove(k);
                var draft=new FuelLimitIntent(a,id,expected,actor,account,character,session,member,faction,target,now);
                pending[a.Uuid]=draft;return draft;
            }
        }
        public FuelLimitIntent Take(int uuid,Guid token,object actor,object account,object character,object session,DateTime now)
        {
            lock(gate)
            {
                if(!pending.TryGetValue(uuid,out var draft)||draft.Token!=token||!draft.Actor(actor,account,character,session))return null;
                pending.Remove(uuid);return now<draft.Expires?draft:null;
            }
        }
    }
}
