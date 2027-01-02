using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.BattlePass.Models;

namespace NeptuneEvo.BattlePass
{
    // Do not reorder an existing mission graph or award a retired task.
    internal static class RetiredBlackMarketMission
    {
        private const int RetiredId = 153;
        internal static bool IsRetired(int id) => id == RetiredId;

        // Existing tasks with actual active callbacks, not new activities.
        // Prefer an identical reward/count; same-difficulty fallback remains an existing task.
        private static readonly HashSet<int> Replacements = new HashSet<int> {
            5,6,8,14,19,26,27,28,29,33,38,39,40,42,45,60,61,62,63,65,66,70,
            76,84,85,86,87,88,89,99,112,148,149,150,151
        };

        internal static bool ReplaceIncomplete(BattlePassData bp, MissionData mission,
            IEnumerable<BattlePassTask> catalog)
        {
            if (bp?.TasksDay == null || bp.TasksWeek == null || mission?.Tasks == null || catalog == null)
                return false;
            var rows = catalog.Where(x => x != null).ToList();
            var retired = rows.FirstOrDefault(x => IsRetired(x.Id));
            var timed = bp.TasksDay.Concat(bp.TasksWeek).Where(x => x != null).ToList();
            var missions = mission.Tasks.Where(x => x != null).ToList();
            var pendingTimed = timed.Where(x => IsRetired(x.Index) && !x.IsDone).ToList();
            var pendingMission = missions.Where(x => IsRetired(x.Index) && !x.IsDone && !x.IsReward).ToList();
            if (pendingTimed.Count + pendingMission.Count == 0) return true;
            if (retired == null) return false;
            var used = new HashSet<int>(timed.Select(x => x.Index).Concat(missions.Select(x => x.Index)));
            var choices = rows.Where(x => Replacements.Contains(x.Id) && x.Diff == retired.Diff &&
                    x.Count > 0 && x.Exp >= 0 && x.MissionMoney >= 0 && !used.Contains(x.Id))
                .GroupBy(x => x.Id).Where(g => g.Count() == 1).Select(g => g.Single())
                .OrderBy(x => x.Count == retired.Count && x.Exp == retired.Exp && x.MissionMoney == retired.MissionMoney ? 0 : 1)
                .ThenBy(x => Math.Abs((long)x.Count-retired.Count))
                .ThenBy(x => Math.Abs((long)x.Exp-retired.Exp))
                .ThenBy(x => Math.Abs((long)x.MissionMoney-retired.MissionMoney))
                .ThenBy(x => x.Id).Take(pendingTimed.Count + pendingMission.Count).ToList();
            // The normal graph has at most 20 missions plus six timed slots,
            // so the active catalogue above has ample candidates. Do not write
            // a partial replacement if malformed persisted state exhausts it.
            if (choices.Count != pendingTimed.Count + pendingMission.Count) return false;
            int index=0;
            foreach (var task in pendingTimed)
            {
                task.Index = choices[index++].Id;
                task.Count = 0;
            }
            foreach (var task in pendingMission)
            {
                task.Index = choices[index++].Id;
                task.Count = 0;
                if (IsRetired(mission.Select)) mission.Select = task.Index;
            }
            return true;
        }
    }
}
