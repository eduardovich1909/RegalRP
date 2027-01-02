using System;

namespace NeptuneEvo.Fractions
{
    // Pure contract for the existing four bar venues. The actor's current
    // shape, membership and server price are checked at the remote entrypoint.
    public static class ClubMenuRules
    {
        public static bool KnownClub(int club) => club>=10&&club<=13;
        public static bool ValidRequest(int action,int index,int club,int currentClub) => KnownClub(club)&&club==currentClub&&action>=0&&action<=3&&index>=0&&index<3&&(action!=3||index==0);
        public static bool CanManage(int club,int memberClub,int rank,int leaderRank) => KnownClub(club)&&club==memberClub&&leaderRank>0&&rank>=Math.Max(1,leaderRank-1)&&rank<=leaderRank;
        public static bool CanPerform(int action,bool manager,bool leader) => action==0 || manager&&(action==1||action==2||action==3&&leader);
        public static bool TryPrice(int basePrice,float modifier,out int price)
        {
            price=0;
            if(basePrice<=0||float.IsNaN(modifier)||float.IsInfinity(modifier)||modifier<0.5f||modifier>1.5f)return false;
            // Preserve the pricing method used by the original server, including
            // Convert.ToInt32 midpoint-to-even rounding of the float product.
            var amount=basePrice*modifier;
            if(amount<=0||amount>=int.MaxValue)return false;
            price=Convert.ToInt32(amount);return price>0;
        }
        public static bool QuoteMatches(int basePrice,float modifier,int expectedPrice) => TryPrice(basePrice,modifier,out var price)&&price==expectedPrice;
    }
}
