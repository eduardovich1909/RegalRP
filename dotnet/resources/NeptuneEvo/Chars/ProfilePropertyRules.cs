using System;

namespace NeptuneEvo.Chars
{
    internal static class ProfilePropertyRules
    {
        private static bool ValidRate(double rate)=>!double.IsNaN(rate)&&!double.IsInfinity(rate)&&rate>=0;
        private static int? NonnegativeRounded(double value)
        {
            if(double.IsNaN(value)||double.IsInfinity(value)||value<0)return null;
            try {return Convert.ToInt32(value);}
            catch(OverflowException){return null;}
        }

        // Match the existing hourly collector (float division) and ATM
        // deposit limit (integer division and the established VIP tariff).
        // They are separate policies; never change either actual payment.
        internal static (int? Limit,int? Hourly,long? PaidHours) Tax(int price,double hourlyRate,
            double depositRate,int vip,bool collecting,long? balance)
        {
            if(price<0)return (null,null,null);
            int days=vip==2?14:vip==3?21:vip==4||vip==5?28:7;
            int? hourly=collecting?(ValidRate(hourlyRate)?NonnegativeRounded(price/100f*hourlyRate):null):0;
            int? limit=ValidRate(depositRate)?NonnegativeRounded(price/100*depositRate*24*days):null;
            long? hours=balance.HasValue&&balance.Value>=0&&hourly.HasValue&&hourly.Value>0
                ?balance.Value/hourly.Value:(long?)null;
            return (limit,hourly,hours);
        }
    }
}
