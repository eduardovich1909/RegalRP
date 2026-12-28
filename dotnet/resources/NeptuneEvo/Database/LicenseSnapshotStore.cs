using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // Ordinary saves share the same live character lock as rewards and exams.
    // Lock the DB row too so external durable edits cannot be overwritten by a stale snapshot.
    internal static class LicenseSnapshotStore
    {
        internal static bool Save(ServerBD db, int uuid, IEnumerable<bool> baseline,
            IEnumerable<bool> runtime, out List<bool> committed)
        {
            committed = null;
            if (uuid <= 0) return false;
            using var tx = db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            var rows = db.Characters.Where(c => c.Uuid == uuid && !c.IsDelete);
            if (rows.Set(c => c.Uuid, c => c.Uuid).Update() != 1) return false;
            var persisted = LicenseSnapshotRules.Decode(rows.Single().Licenses);
            if (!LicenseSnapshotRules.TryMerge(baseline, runtime, persisted, out var merged)) return false;
            if (rows.Set(c => c.Licenses, JsonSerializer.Serialize(merged)).Update() != 1)
                throw new InvalidOperationException("License snapshot save incomplete.");
            tx.Commit();
            committed = merged;
            return true;
        }
    }
}
