using System;
using System.Linq;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using NeptuneEvo.Database;
using LinqToDB;
using global::Database;

namespace NeptuneEvo.Players.Phone.Sim
{
    public class Repository
    {
        private static readonly ConcurrentDictionary<int, byte> SimCards = new ConcurrentDictionary<int, byte>();

        // Returns a candidate, not an assignment. The inserting store must
        // reserve/check it in the durable transaction before publishing.
        public static int GenerateSimCard(int minValue = 1000000, int maxValue = 9999999)
        {
            if(minValue<1||maxValue<=minValue||maxValue>1_000_000_000)return -1;
            for(int i=0;i<128;i++)
            {
                int candidate=RandomNumberGenerator.GetInt32(minValue,maxValue);
                if(PurchaseStore.ValidSimNumber(candidate)&&!Contains(candidate))return candidate;
            }
            return -1;
        }

        public static void Add(int sim)
        {
            if(sim>0)SimCards.TryAdd(sim,0);
        }

        // A reset destroys the installed number, not a physical SIM item.
        // Reconcile the process cache only while holding its durable numeric
        // mutex, so a newly assigned number cannot be removed by old cleanup.
        internal static void ReconcileReleased(int sim)
        {
            if(!PurchaseStore.ValidSimNumber(sim))return;
            using var db=new ServerBD("MainDB");
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!PurchaseStore.AcquireSimMutex(db,sim)||PurchaseStore.IsRetiredSim(db,sim)||db.Characters.Any(c=>c.Sim==sim)||
                PurchaseStore.CountSimItems(db,sim)!=0||PurchaseStore.HasPendingSim(db,sim))return;
            Remove(sim);tx.Commit();
        }
        public static void Remove(int sim)=>SimCards.TryRemove(sim,out _);
        public static bool Contains(int sim)=>SimCards.ContainsKey(sim);
    }
}
