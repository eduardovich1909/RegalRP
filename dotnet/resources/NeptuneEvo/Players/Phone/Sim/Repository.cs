using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using NeptuneEvo.Database;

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

        public static void Remove(int sim)=>SimCards.TryRemove(sim,out _);
        public static bool Contains(int sim)=>SimCards.ContainsKey(sim);
    }
}
