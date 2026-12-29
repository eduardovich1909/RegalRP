using System;
using System.Linq;
using System.Threading;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public enum FractionResourceKind { Materials=1,Drugs=2,Medkits=3 }
    public readonly struct FractionResourceSnapshot:IEquatable<FractionResourceSnapshot>
    {
        public readonly int Materials,Drugs,Medkits;
        public FractionResourceSnapshot(int materials,int drugs,int medkits){Materials=materials;Drugs=drugs;Medkits=medkits;}
        public bool Valid=>Materials>=0&&Drugs>=0&&Medkits>=0;
        public int Get(FractionResourceKind kind)=>kind==FractionResourceKind.Materials?Materials:kind==FractionResourceKind.Drugs?Drugs:kind==FractionResourceKind.Medkits?Medkits:throw new ArgumentOutOfRangeException(nameof(kind));
        public bool TrySet(FractionResourceKind kind,int amount,out FractionResourceSnapshot next)
        {
            next=default;
            if(!Valid||amount<0)return false;
            switch(kind)
            {
                case FractionResourceKind.Materials:next=new FractionResourceSnapshot(amount,Drugs,Medkits);return true;
                case FractionResourceKind.Drugs:next=new FractionResourceSnapshot(Materials,amount,Medkits);return true;
                case FractionResourceKind.Medkits:next=new FractionResourceSnapshot(Materials,Drugs,amount);return true;
                default:return false;
            }
        }
        public bool TryAdjust(FractionResourceKind kind,long delta,out FractionResourceSnapshot next)
        {
            next=default;
            if(!Enum.IsDefined(typeof(FractionResourceKind),kind)||!Valid)return false;
            int current=Get(kind);
            if(delta<-(long)current||delta>int.MaxValue-(long)current)return false;
            return TrySet(kind,(int)(current+delta),out next);
        }
        public bool Equals(FractionResourceSnapshot other)=>Materials==other.Materials&&Drugs==other.Drugs&&Medkits==other.Medkits;
        public override bool Equals(object other)=>other is FractionResourceSnapshot s&&Equals(s);
        public override int GetHashCode()=>HashCode.Combine(Materials,Drugs,Medkits);
        public static bool operator ==(FractionResourceSnapshot a,FractionResourceSnapshot b)=>a.Equals(b);
        public static bool operator !=(FractionResourceSnapshot a,FractionResourceSnapshot b)=>!a.Equals(b);
    }
    public sealed class FractionResourceState
    {
        private sealed class Box {internal readonly FractionResourceSnapshot Value;internal Box(FractionResourceSnapshot s){Value=s;}}
        private readonly object gate=new object();
        private Box current=new Box(default);
        private FractionResourceSnapshot? persisted;
        private bool frozen;
        public FractionResourceSnapshot Current=>Volatile.Read(ref current).Value;
        public bool Frozen=>Volatile.Read(ref frozen);
        public bool IsQuiet
        {
            get
            {
                if(Monitor.IsEntered(gate)||!Monitor.TryEnter(gate))return false;
                try{return persisted.HasValue&&!frozen&&persisted.Value==Current;}
                finally{Monitor.Exit(gate);}
            }
        }
        public bool Initialize(FractionResourceSnapshot snapshot)
        {
            lock(gate)
            {
                if(persisted.HasValue||frozen)return false;
                // Keep a corrupt legacy value visible without overwriting it.
                Volatile.Write(ref current,new Box(snapshot));
                if(!snapshot.Valid){Volatile.Write(ref frozen,true);return false;}
                persisted=snapshot;return true;
            }
        }
        public Lease TryAcquire(int timeout=0)
        {
            if(timeout<0||timeout>5000||!Monitor.TryEnter(gate,timeout))return null;
            if(!persisted.HasValue||frozen){Monitor.Exit(gate);return null;}
            return new Lease(this);
        }
        public sealed class Lease:IDisposable
        {
            private FractionResourceState state;
            internal Lease(FractionResourceState owner){state=owner;}
            private bool Held=>state!=null&&Monitor.IsEntered(state.gate)&&!state.frozen&&state.persisted.HasValue;
            public FractionResourceSnapshot Current=>Held?state.Current:throw new InvalidOperationException("Fraction resource lease is not writable.");
            public FractionResourceSnapshot Persisted=>Held?state.persisted.Value:throw new InvalidOperationException("Fraction resource lease is not writable.");
            public bool CanAdjust(FractionResourceKind kind,long delta)=>Held&&state.Current.TryAdjust(kind,delta,out _);
            public bool Adjust(FractionResourceKind kind,long delta)
            {
                if(!Held||!state.Current.TryAdjust(kind,delta,out var next))return false;
                Volatile.Write(ref state.current,new Box(next));return true;
            }
            public bool Set(FractionResourceKind kind,int value)
            {
                if(!Held||!state.Current.TrySet(kind,value,out var next))return false;
                Volatile.Write(ref state.current,new Box(next));return true;
            }
            // A legacy grant is a separate durable inventory operation.
            // If it reports an uncertain native/DB outcome, quarantine this
            // counterpart rather than applying/retrying an unconfirmed debit.
            public int GuardGrant(Func<bool> blocked,Func<int> grant)
            {
                if(!Held||blocked==null||grant==null||blocked())return -1;
                try
                {
                    int result=grant();
                    if(blocked()){Freeze();return -1;}
                    return result;
                }
                catch{Freeze();throw;}
            }
            public bool PublishCommitted(FractionResourceSnapshot expectedBaseline,FractionResourceSnapshot expectedCurrent,FractionResourceSnapshot confirmed)
            {
                if(!Held||state.persisted!=expectedBaseline||state.Current!=expectedCurrent||!confirmed.Valid)return false;
                state.persisted=confirmed;Volatile.Write(ref state.current,new Box(confirmed));return true;
            }
            public void Freeze(){if(state!=null&&Monitor.IsEntered(state.gate))Volatile.Write(ref state.frozen,true);}
            public void Dispose()
            {
                if(state==null)return;
                var owner=state;
                if(!Monitor.IsEntered(owner.gate))throw new SynchronizationLockException();
                state=null;Monitor.Exit(owner.gate);
            }
        }
        public bool TrySave(Func<FractionResourceSnapshot,FractionResourceSnapshot,bool> write)
        {
            if(write==null)return false;
            using var lease=TryAcquire(2000);
            if(lease==null)return false;
            var baseline=lease.Persisted;var live=lease.Current;
            if(baseline==live)return true;
            try
            {
                if(!write(baseline,live)||!lease.PublishCommitted(baseline,live,live)){lease.Freeze();return false;}
                return true;
            }
            catch(Exception){lease.Freeze();return false;}
        }
    }
    public static class FractionResourceStore
    {
        public static FractionResourceSnapshot? Read(ServerBD db,int fractionId)
        {
            if(db==null||fractionId<=0)return null;
            var row=db.Fractions.SingleOrDefault(f=>f.Id==fractionId);
            if(row==null)return null;
            var result=new FractionResourceSnapshot(row.Mats,row.Drugs,row.Medkits);
            return result.Valid?result:(FractionResourceSnapshot?)null;
        }
        public static bool Save(ServerBD db,int fractionId,FractionResourceSnapshot baseline,FractionResourceSnapshot next)=>
            db!=null&&fractionId>0&&baseline.Valid&&next.Valid&&db.Fractions.Where(f=>f.Id==fractionId&&f.Mats==baseline.Materials&&f.Drugs==baseline.Drugs&&f.Medkits==baseline.Medkits)
                .Set(f=>f.Mats,next.Materials).Set(f=>f.Drugs,next.Drugs).Set(f=>f.Medkits,next.Medkits).Update()==1;
    }
}
