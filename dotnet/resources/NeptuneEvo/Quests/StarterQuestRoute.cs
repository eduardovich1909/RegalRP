using System.Collections.Generic;

namespace NeptuneEvo.Quests
{
    // Navigation only. Never grants a license, completes a quest or changes rewards.
    public static class StarterQuestRoute
    {
        public enum Destination { Unavailable, Mentor, DrivingSchool }

        public static Destination Resolve(int line, bool active, bool licenseStateUncertain, IReadOnlyList<bool> licenses, bool readyToClaim = false)
        {
            if (!active || line < 0 || line >= 35) return Destination.Unavailable;
            if (line != 7 || readyToClaim) return Destination.Mentor;
            if (licenseStateUncertain || licenses == null || licenses.Count <= 1) return Destination.Unavailable;
            return licenses[1] ? Destination.Mentor : Destination.DrivingSchool;
        }
    }
}
