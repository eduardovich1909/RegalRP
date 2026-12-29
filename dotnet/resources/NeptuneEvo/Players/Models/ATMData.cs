namespace NeptuneEvo.Players.Models
{
    public class ATMData
    {
        public int Type { get; set; } = -1;
        // Actual business ID, not a mutable index in the character's list.
        public int BizID { get; set; } = -1;
        public int[] BizChoices { get; set; } = System.Array.Empty<int>();
        public long BizEpoch { get; set; } = -1;
        public int BizBankId { get; set; } = -1;
        public int BizType { get; set; } = -1;
        public int BizPrice { get; set; }
        public double BizRate { get; set; }
        public int BizVip { get; set; } = -1;
        public void ClearBusinessSelection()
        {
            BizChoices=System.Array.Empty<int>();BizID=-1;BizEpoch=-1;BizBankId=-1;BizType=-1;BizPrice=0;BizRate=0;BizVip=-1;
        }
        public int Amount { get; set; } = 0;
    }
}
