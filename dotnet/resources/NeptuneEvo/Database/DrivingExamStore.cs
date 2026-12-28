using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    internal enum ExamStoreStatus { Rejected, Applied, ReloadRequired, AlreadyLicensed }

    // The Money writer gate and exact live actor locks must be held by the caller.
    // The exam itself is session-scoped: its paid fee is nonrefundable after commit.
    // No DB schema changes: persist debit and final license in separate atomic transactions.
    internal static class DrivingExamStore
    {
        internal static ExamStoreStatus Pay(ServerBD db, string login, int uuid, int expectedCash, int category, int price,
            IEnumerable<bool> baseline, IEnumerable<bool> runtime, out List<bool> committed)
            => Apply(db, login, uuid, expectedCash, category, price, false, baseline, runtime, out committed);

        internal static ExamStoreStatus Award(ServerBD db, string login, int uuid, int expectedCash, int category,
            IEnumerable<bool> baseline, IEnumerable<bool> runtime, out List<bool> committed)
            => Apply(db, login, uuid, expectedCash, category, 0, true, baseline, runtime, out committed);

        private static ExamStoreStatus Apply(ServerBD db, string login, int uuid, int expectedCash, int category, int price, bool award,
            IEnumerable<bool> baseline, IEnumerable<bool> runtime, out List<bool> committed)
        {
            committed = null;
            if (uuid <= 0 || expectedCash < 0 || category < 0 || category >= 3 ||
                (!award && (price <= 0 || price > expectedCash))) return ExamStoreStatus.Rejected;
            string exact = PurchaseStore.ExactAccount(db, login);
            if (exact == null) return ExamStoreStatus.Rejected;
            using var tx = db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            // Same DB lock order as case/package/ordinary reward persistence.
            var accounts = db.Accounts.Where(a => a.Login == exact);
            if (accounts.Set(a => a.Redbucks, a => a.Redbucks).Update() != 1 ||
                !CompensationStore.Owns(accounts.Single(), uuid)) return ExamStoreStatus.Rejected;
            var characters = db.Characters.Where(c => c.Uuid == uuid && !c.IsDelete);
            if (characters.Set(c => c.Money, c => c.Money).Update() != 1) return ExamStoreStatus.Rejected;
            var row = characters.Single();
            if (row.Money != expectedCash) return ExamStoreStatus.ReloadRequired;
            var persisted = LicenseSnapshotRules.Decode(row.Licenses);
            var live = LicenseSnapshotRules.Normalize(runtime);
            if (!LicenseSnapshotRules.TryMerge(baseline, live, persisted, out var licenses))
                return ExamStoreStatus.ReloadRequired;
            // Do not repeatedly award an independently granted category, or undo a pending
            // revocation of that category after the exam began. Reconcile the snapshot only.
            bool alreadyLicensed = licenses[category] || (award && (live[category] || persisted[category]));
            if (award && !alreadyLicensed) licenses[category] = true;
            var update = characters.Set(c => c.Licenses, JsonSerializer.Serialize(licenses));
            if (!award && !alreadyLicensed) update = update.Set(c => c.Money, expectedCash - price);
            if (update.Update() != 1) throw new InvalidOperationException("Driving exam update incomplete.");
            tx.Commit();
            committed = licenses;
            return alreadyLicensed ? ExamStoreStatus.AlreadyLicensed : ExamStoreStatus.Applied;
        }
    }
}
