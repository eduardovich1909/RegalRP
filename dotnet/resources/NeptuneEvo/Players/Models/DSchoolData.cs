using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Models
{
    public class DSchoolData
    {
        internal NeptuneEvo.Core.DrivingExamRules Exam { get; set; }
        internal string ExamToken { get; set; }
        internal bool PaymentConfirmed { get; set; }
        public int OwnerUuid { get; set; } = -1;
        public long NextAttemptAt { get; set; }
        public ExtVehicle Vehicle { get; set; } = null;
        public byte License { get; set; } = 255;
        public short Check { get; set; } = -1;
        public bool IsDriving { get; set; } = false;
    }
}
