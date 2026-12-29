using System;
using System.Threading;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    // One instance for the authoritative fraction. Every writer requires the
    // same lease, and background persistence never snapshots money outside it.
    public sealed class FractionTreasuryState
    {
        private readonly object Gate=new object();
        private int current;
        private int? persisted;
        private bool frozen;
        public int Balance=>Volatile.Read(ref current);
        public bool Frozen=>Volatile.Read(ref frozen);
        // Controlled restart must not exit with a pending, uncertain, unloaded,
        // or actively leased treasury, even when the ordinary queues are empty.
        public bool IsQuiet
        {
            get
            {
                if(Monitor.IsEntered(Gate)||!Monitor.TryEnter(Gate))return false;
                try{return persisted.HasValue&&!frozen&&persisted.Value==current;}
                finally{Monitor.Exit(Gate);}
            }
        }

        public bool Initialize(int durableBalance)
        {
            lock(Gate)
            {
                if(persisted.HasValue||frozen)return false;
                persisted=durableBalance;
                Volatile.Write(ref current,durableBalance);
                return true;
            }
        }

        // Game thread writers fail immediately rather than wait while holding
        // another actor/stock lock. Persistence may wait a bounded time.
        public Lease TryAcquire(int timeoutMilliseconds=0)
        {
            if(timeoutMilliseconds<0||timeoutMilliseconds>5000)return null;
            if(!Monitor.TryEnter(Gate,timeoutMilliseconds))return null;
            if(!persisted.HasValue||frozen){Monitor.Exit(Gate);return null;}
            return new Lease(this);
        }

        public sealed class Lease:IDisposable
        {
            private FractionTreasuryState state;
            internal Lease(FractionTreasuryState owner){state=owner;}
            private bool Held=>state!=null&&Monitor.IsEntered(state.Gate)&&!state.frozen&&state.persisted.HasValue;
            public int Current=>Held?state.current:throw new InvalidOperationException("Treasury lease is not writable.");
            public int Persisted=>Held?state.persisted.Value:throw new InvalidOperationException("Treasury lease is not writable.");
            public bool CanAdjust(long delta)=>Held&&delta>=int.MinValue-(long)state.current&&delta<=int.MaxValue-(long)state.current;
            public bool Adjust(long delta)
            {
                if(!CanAdjust(delta))return false;
                Volatile.Write(ref state.current,checked((int)(state.current+delta)));
                return true;
            }
            public bool Set(int amount)
            {
                if(!Held)return false;
                Volatile.Write(ref state.current,amount);
                return true;
            }
            // Only after a known committed transaction that used the exact
            // baseline and all pending runtime deltas. Unknown outcomes freeze.
            public bool PublishCommitted(int expectedBaseline,int expectedCurrent,int confirmed)
            {
                if(!Held||state.persisted!=expectedBaseline||state.current!=expectedCurrent)return false;
                state.persisted=confirmed;
                Volatile.Write(ref state.current,confirmed);
                return true;
            }
            public void Freeze()
            {
                if(state!=null&&Monitor.IsEntered(state.Gate))Volatile.Write(ref state.frozen,true);
            }
            public void Dispose()
            {
                if(state==null)return;
                var owner=state;
                if(!Monitor.IsEntered(owner.Gate))throw new SynchronizationLockException("Treasury lease belongs to another thread.");
                state=null;
                Monitor.Exit(owner.Gate);
            }
        }

        public bool TrySave(Func<int,int,bool> write)
        {
            if(write==null)return false;
            using var lease=TryAcquire(2000);
            if(lease==null)return false;
            int baseline=lease.Persisted,live=lease.Current;
            if(baseline==live)return true;
            try
            {
                if(!write(baseline,live)||!lease.PublishCommitted(baseline,live,live))
                {lease.Freeze();return false;}
                return true;
            }
            catch(Exception){lease.Freeze();return false;}
        }
    }

    public static class FractionTreasuryStore
    {
        // A pending committed stock transfer freezes the affected treasury or actor.
        // FOR UPDATE is intentional for callers using repeatable-read inventory transactions.
        public static bool HasPendingCashStock(ServerBD db,int fractionId,int actor)=>db==null||
            db.Query<string>("SELECT operation FROM fraction_stock_money_receipts WHERE published=0 AND (fraction_id=@fraction OR actor=@actor) FOR UPDATE",
                new DataParameter("fraction",fractionId),new DataParameter("actor",actor)).Any();

        // Atomic single SQL statement: an old full-money snapshot cannot overwrite
        // a newer durable balance. Caller holds the exact treasury lease.
        public static bool Save(ServerBD db,int fractionId,int baseline,int next)=>
            fractionId>0&&db.Fractions.Where(f=>f.Id==fractionId&&f.Money==baseline)
                .Set(f=>f.Money,next).Update()==1;
    }
}
