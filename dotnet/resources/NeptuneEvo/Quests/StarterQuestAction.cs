namespace NeptuneEvo.Quests
{
    public enum StarterQuestAction { Perform, Take }

    // The starter dialogue has two informational transitions and one initial
    // acceptance; all paid/item/EXP rewards require completed authoritative work.
    public static class StarterQuestActions
    {
        public static bool IsRewardLine(int line) =>
            line == 2 || line == 7 || line == 8 || line == 9 ||
            line == 10 || line == 11 || line == 20 || line == 21 || line == 23 ||
            line == 24 || line == 25 || line == 26 || line == 28 || line == 29 ||
            line == 30 || line == 31 || line == 33;

        public static bool Allows(StarterQuestAction action, int line, int status, bool complete,
            int shownLine, int shownStatus, bool shownComplete)
        {
            if (line != shownLine || status != shownStatus || complete != shownComplete)
                return false;
            bool rewardLine = IsRewardLine(line);
            if (action == StarterQuestAction.Perform)
                return rewardLine ? status == 1 && complete
                    : (line == 3 || line == 34) && status == 0 && !complete;
            if (action == StarterQuestAction.Take)
                return status == 0 && (rewardLine || (line == 0 && !complete));
            return false;
        }
    }
}
