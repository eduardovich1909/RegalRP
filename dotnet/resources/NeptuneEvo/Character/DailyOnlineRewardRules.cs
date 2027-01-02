using System;
using System.Globalization;

namespace NeptuneEvo.Character
{
    internal readonly struct DailyOnlineRewardResult
    {
        public readonly int ActiveMilliseconds, Claimed, Credit;
        public DailyOnlineRewardResult(int elapsed,int claimed,int credit)
        { ActiveMilliseconds=elapsed;Claimed=claimed;Credit=credit; }
    }
    internal static class DailyOnlineRewardRules
    {
        public const int FirstMilliseconds=7200000, LastMilliseconds=10800000;
        public const int FirstReward=150, SecondReward=250;
        public const int CheckpointMilliseconds=30000, MaxBatchMilliseconds=3600000;
        // Moscow is fixed UTC+3, hence 06:00 Moscow = 03:00 UTC. Never use
        // DateTime.Now or a machine-local timezone for this reward calendar.
        private static readonly TimeSpan BoundaryOffset=TimeSpan.FromHours(3);
        public static string Day(DateTimeOffset utc)=>utc.ToUniversalTime().Subtract(BoundaryOffset).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        public static bool LegacyActive(DateTimeOffset utc,string activation)=>ValidDay(activation)&&string.CompareOrdinal(Day(utc),activation)<0;
        public static bool ValidDay(string day)=>DateTime.TryParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
        public static DateTimeOffset ResetUtc(string day)
        {
            var date=DateTime.ParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            return new DateTimeOffset(date.AddDays(1).Add(BoundaryOffset),TimeSpan.Zero);
        }
        public static bool ValidState(int elapsed,int claimed)=>elapsed>=0&&elapsed<=LastMilliseconds&&
            (claimed==0||claimed==1&&elapsed>=FirstMilliseconds||claimed==3&&elapsed>=LastMilliseconds);
        public static DailyOnlineRewardResult Accrue(int elapsed,int claimed,int additional,int balance)
        {
            if(!ValidState(elapsed,claimed)||additional<0||additional>MaxBatchMilliseconds||balance<0)
                throw new ArgumentOutOfRangeException();
            int next=Math.Min(LastMilliseconds,elapsed+additional),credit=0;
            if(claimed==0&&next>=FirstMilliseconds&&balance<=int.MaxValue-FirstReward)
            {claimed=1;credit=FirstReward;}
            if(claimed==1&&next>=LastMilliseconds&&balance<=int.MaxValue-credit-SecondReward)
            {claimed=3;credit+=SecondReward;}
            return new DailyOnlineRewardResult(next,claimed,credit);
        }
        public static void Split(DateTimeOffset start,int elapsed,Action<string,int> add)
        {
            if(elapsed<=0)return;
            string day=Day(start);
            int before=(int)Math.Min(elapsed,Math.Max(0,(ResetUtc(day)-start).TotalMilliseconds));
            if(before>0)add(day,before);
            if(before<elapsed)add(Day(start.AddMilliseconds(elapsed)),elapsed-before);
        }
    }

    // Prospective verified server activity only, with bounded observation gaps
    // and UTC/monotonic consistency; raw AFK=false never renews activity.
    internal sealed class DailyOnlineActivity
    {
        private long? previousTick,activeUntil;
        private DateTimeOffset previousUtc;
        public bool Active {get;private set;}
        public void Sample(long now,DateTimeOffset utc,bool eligible,bool evidence,int timeout,Action<string,int> add)
        {
            var before=previousTick;var start=previousUtc;
            previousTick=now;previousUtc=utc.ToUniversalTime();
            if(!eligible){activeUntil=null;Active=false;return;}
            if(!before.HasValue||now<before.Value||now-before.Value>15000||
                Math.Abs((utc-start).TotalMilliseconds-(now-before.Value))>1000)
            {activeUntil=null;Active=false;if(evidence){activeUntil=now+timeout;Active=true;}return;}
            if(activeUntil.HasValue)
            {
                int accrued=(int)Math.Max(0,Math.Min(now,activeUntil.Value)-before.Value);
                DailyOnlineRewardRules.Split(start,accrued,add);
            }
            if(evidence)activeUntil=now+timeout;
            Active=activeUntil.HasValue&&now<activeUntil.Value;
        }
    }
}
