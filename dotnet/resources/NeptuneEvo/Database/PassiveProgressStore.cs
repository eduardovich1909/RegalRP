using System;
using System.Linq;
using global::Database;
using LinqToDB;
using NeptuneEvo.Character;

namespace NeptuneEvo.Database
{
    internal enum PassiveStoreStatus { Applied, Rejected, ReloadRequired }

    // Called with exact live account -> character -> writer gate held.
    // The full current runtime progression and passive remainder are committed together.
    internal static class PassiveProgressStore
    {
        public static PassiveStoreStatus Commit(ServerBD db, string login, int uuid,
            int baselineLevel, int baselineExp, int level, int exp, int expectedRemainder,
            ulong expectedRevision, int elapsed, out PassiveProgressResult result, out ulong revision)
        {
            result = default;
            revision = 0;
            if (expectedRevision == ulong.MaxValue) return PassiveStoreStatus.ReloadRequired;
            if (uuid <= 0 || baselineLevel < 0 || baselineExp < 0 || level < 0 || exp < 0 ||
                !PassiveProgressRules.ValidRemainder(expectedRemainder) ||
                elapsed <= 0 || elapsed > PassiveProgressRules.MaxBatchMilliseconds)
                return PassiveStoreStatus.Rejected;
            PassiveProgressResult next;
            try { next = PassiveProgressRules.Accrue(level, exp, expectedRemainder, elapsed); }
            catch (OverflowException) { return PassiveStoreStatus.ReloadRequired; }
            var exact = PurchaseStore.ExactAccount(db, login);
            if (exact == null) return PassiveStoreStatus.Rejected;
            using var tx = db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var accounts = db.Accounts.Where(a => a.Login == exact);
            if (accounts.Set(a => a.Redbucks, a => a.Redbucks).Update() != 1 ||
                !CompensationStore.Owns(accounts.Single(), uuid)) return PassiveStoreStatus.Rejected;
            var characters = db.Characters.Where(c => c.Uuid == uuid && !c.IsDelete);
            if (characters.Set(c => c.Uuid, c => c.Uuid).Update() != 1) return PassiveStoreStatus.Rejected;
            var row = characters.Single();
            if (row.Lvl != baselineLevel || row.Exp != baselineExp || row.PassiveXpMs != expectedRemainder || row.PassiveXpRevision != expectedRevision)
                return PassiveStoreStatus.ReloadRequired;
            ulong nextRevision = expectedRevision + 1;
            // Even when a full hour and an authorized pending XP correction yield the
            // identical XP/remainder snapshot, an older reservation cannot commit twice.
            if (characters.Set(c => c.Lvl, next.Level).Set(c => c.Exp, next.Exp)
                .Set(c => c.PassiveXpMs, next.Remainder).Set(c => c.PassiveXpRevision, nextRevision).Update() != 1)
                throw new InvalidOperationException("Passive progression update incomplete.");
            tx.Commit();
            result = next;
            revision = nextRevision;
            return PassiveStoreStatus.Applied;
        }
    }
}
