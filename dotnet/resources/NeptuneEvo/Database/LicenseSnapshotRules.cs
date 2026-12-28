using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace NeptuneEvo.Database
{
    // All snapshots are copies. A boolean difference is interpreted relative to
    // the last confirmed persisted value, never by OR (which resurrects revocations).
    public static class LicenseSnapshotRules
    {
        public static List<bool> Normalize(IEnumerable<bool> source)
        {
            var copy = source?.Take(33).ToList();
            if (copy == null || copy.Count < 8 || copy.Count > 32) return null;
            if (copy.Count == 8) copy.Add(false);
            return copy;
        }

        public static List<bool> Decode(string json)
        {
            // SQL NULL is the original uninitialized legacy schema value.
            if (json == null) return Enumerable.Repeat(false, 9).ToList();
            try { return Normalize(JsonSerializer.Deserialize<List<bool>>(json)); }
            catch (JsonException) { return null; }
        }

        public static bool TryMerge(IEnumerable<bool> baseline, IEnumerable<bool> runtime,
            IEnumerable<bool> persisted, out List<bool> merged)
        {
            var live = Normalize(runtime);
            var db = Normalize(persisted);
            var previous = Normalize(baseline);
            merged = null;
            if (live == null || db == null || live.Count != db.Count) return false;
            if (live.SequenceEqual(db)) { merged = live; return true; }
            if (previous == null || previous.Count != live.Count) return false;
            for (int i = 0; i < live.Count; i++)
            {
                if (live[i] == db[i]) continue;
                if (live[i] == previous[i]) live[i] = db[i];
                else if (db[i] != previous[i]) return false;
                // Otherwise DB did not change from baseline: retain explicit runtime edit.
            }
            merged = live;
            return true;
        }
    }
}
