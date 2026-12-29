namespace NeptuneEvo.Players.Models
{
    public class HouseData
    {
        public bool Editing { get; set; } = false;
        public int EditID { get; set; } = -1;
        public int EditHouseID { get; set; } = -1;
        public long EditOwnershipEpoch { get; set; } = -1;
        public int InvitedHouseID { get; set; } = -1;
    }
}
