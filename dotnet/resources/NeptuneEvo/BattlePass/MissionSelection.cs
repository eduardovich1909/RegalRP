using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.BattlePass.Models;

namespace NeptuneEvo.BattlePass
{
    // A mission graph has positional prerequisites. Never install a partial
    // graph, and never charge for a rotation that cannot be prepared.
    internal static class MissionSelection
    {
        internal static List<int> Draw(IEnumerable<BattlePassTask> catalog, IEnumerable<int> excluded,
            int count, IReadOnlyDictionary<int, BattlePassRewardDiff> slotDifficulty, Random random)
        {
            if (catalog == null || excluded == null || count <= 0 || random == null)
                return new List<int>();
            var rows = catalog.ToList();
            if (rows.Any(x => x == null) || rows.Select(x => x.Id).Distinct().Count() != rows.Count)
                return new List<int>();
            var blocked = new HashSet<int>(excluded);
            var remaining = rows.Where(x => !blocked.Contains(x.Id)).ToList();
            if (remaining.Count < count) return new List<int>();
            var result = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                var candidates = remaining;
                if (slotDifficulty != null)
                {
                    if (!slotDifficulty.TryGetValue(i, out var difficulty)) return new List<int>();
                    candidates = remaining.Where(x => x.Diff == difficulty).ToList();
                }
                if (candidates.Count == 0) return new List<int>();
                var selected = candidates[random.Next(candidates.Count)];
                remaining.Remove(selected);
                result.Add(selected.Id);
            }
            return result;
        }

        // Daily rotation must not discard the separate prerequisite chain.
        // A free initial graph is the only empty state allowed; both refresh
        // paths preserve unfinished, earned-unclaimed, or ambiguous legacy rows.
        internal static bool CanRefresh(MissionData data, int count, bool paid)
        {
            if (data?.Tasks == null || count <= 0 || data.Select != -1) return false;
            if (data.Tasks.Count == 0) return !paid;
            return data.Tasks.Count == count &&
                data.Tasks.All(x => x != null && x.Index >= 0 && x.Count > 0 && x.IsDone && x.IsReward) &&
                data.Tasks.Select(x => x.Index).Distinct().Count() == count;
        }

        // Prepare the full new graph before invoking the existing balance
        // operation. A false debit leaves the old object and selection intact.
        internal static bool TryReplace(MissionData data, IReadOnlyList<int> ids, int count,
            Func<bool> tryDebit = null)
        {
            if (data == null || ids == null || count <= 0 || ids.Count != count ||
                ids.Any(x => x < 0) || ids.Distinct().Count() != count)
                return false;
            var tasks = ids.Select(x => new MissionTasks { Index = x }).ToList();
            if (tryDebit != null && !tryDebit()) return false;
            data.Tasks = tasks;
            data.Select = tasks[0].Index;
            return true;
        }
    }
}
