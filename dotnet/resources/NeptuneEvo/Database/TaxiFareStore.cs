using System;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // The existing wallet settlement callback compares both persisted balances.
    // Wrap it in a transaction so either both transfers commit or neither does.
    // Caller owns the existing character locks and Money.WriteGate.
    public static class TaxiFareStore
    {
        public static bool Settle(ServerBD db,Func<bool> transfer)
        {
            if(db==null||transfer==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!transfer())return false;
            tx.Commit();
            return true;
        }
    }
}
