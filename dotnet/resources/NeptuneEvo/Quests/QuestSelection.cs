using System;
using System.Collections.Generic;
using NeptuneEvo.Character.Models;

namespace NeptuneEvo.Quests
{
    // One exact server quest row is required for a pin or an admin skip.
    public static class QuestSelection
    {
        public static bool IsActorName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 42) return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        public static QuestData FindActive(IReadOnlyList<QuestData> rows, string actor)
        {
            if (rows == null || !IsActorName(actor)) return null;
            QuestData match = null;
            foreach (var row in rows)
            {
                if (row == null || !string.Equals(row.ActorName, actor, StringComparison.Ordinal)) continue;
                if (match != null) return null;
                match = row;
            }
            if (match == null || !match.Use || match.Line < 0 ||
                (actor == "npc_zdobich" && match.Line >= 35)) return null;
            return match;
        }

        public static string Normalize(IReadOnlyList<QuestData> rows, string selected)
        {
            if (FindActive(rows, selected) != null) return selected;
            if (rows != null)
                foreach (var row in rows)
                    if (row != null && FindActive(rows, row.ActorName) != null) return row.ActorName;
            return string.Empty;
        }

        // Acceptance changes only the status; work already recorded on this
        // exact line remains done (including one-time purchases or licenses).
        public static QuestData TryAcceptStarter(IReadOnlyList<QuestData> rows, int line,
            DateTime time, int shownStatus, bool shownComplete)
        {
            var row = FindActive(rows, "npc_zdobich");
            if (row == null || row.Time != time || row.Line != line ||
                !StarterQuestActions.IsRewardLine(line) ||
                !StarterQuestActions.Allows(StarterQuestAction.Take, row.Line, row.Status,
                    row.Complete, line, shownStatus, shownComplete)) return null;
            row.Status = 1;
            return row;
        }

        public static bool MatchesStarterSnapshot(IReadOnlyList<QuestData> rows, QuestData expected,
            int line, DateTime time, int status, bool complete)
            => expected != null && ReferenceEquals(FindActive(rows, "npc_zdobich"), expected) &&
               expected.Line == line && expected.Time == time && expected.Status == status &&
               expected.Complete == complete;

        public static bool TryMarkComplete(IReadOnlyList<QuestData> rows, string actor)
        {
            var row = FindActive(rows, actor);
            if (row == null || row.Complete ||
                (actor == "npc_zdobich" && !StarterQuestActions.IsRewardLine(row.Line))) return false;
            // Do not advance to the next quest or grant a reward here. The
            // existing mentor claim path remains in charge of both.
            row.Status = 1;
            row.Complete = true;
            row.Stage = (sbyte)Math.Max(1, (int)row.Stage);
            return true;
        }
    }
}
