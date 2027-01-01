using System;
using System.Collections.Generic;

namespace NeptuneEvo.Core
{
    public readonly struct MileagePoint
    {
        public readonly double X,Y,Z;
        public MileagePoint(double x,double y,double z){X=x;Y=y;Z=z;}
        internal bool Valid=>Finite(X)&&Finite(Y)&&Finite(Z);
        private static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n)&&Math.Abs(n)<=1000000;
    }

    // Distances are derived from successive server-observed native positions.
    // Units are centimeters; the existing taxi tariff is $30/100000cm (1km).
    public static class VehicleMileageRules
    {
        // The player array and tracked keys are snapshots from the same Tick.
        // Match Enumerable.Contains default equality; preserve key traversal order.
        internal static IEnumerable<T> FindDisconnected<T>(T[] players,ICollection<T> tracked)
        {
            if(tracked.Count==0)return Array.Empty<T>();
            // A small tracked list costs less to scan on the measured 500/1000-player snapshots.
            // Avoid the full index allocation at low load; dense cleanup is linear.
            return EnumerateDisconnected(players,tracked,players.Length>=128&&tracked.Count>=128);
        }
        private static IEnumerable<T> EnumerateDisconnected<T>(T[] players,ICollection<T> tracked,bool useIndex)
        {
            var live=useIndex?new HashSet<T>(players):null;
            foreach(var driver in tracked)
                if(live!=null?!live.Contains(driver):Array.IndexOf(players,driver)<0)yield return driver;
        }
        public const int SampleIntervalMs=1000;
        public const int CentimetersPerKm=100000;
        public const int TaxiPricePerKm=30;
        private const double MaxMetersPerSecond=180,MaxTaxiMetersPerSecond=90,MaxTaxiVerticalPerSecond=30;
        public static bool TryMeasure(MileagePoint previous,MileagePoint next,long elapsedMs,out int total,out int taxi)
        {
            total=0;taxi=-1;
            if(!previous.Valid||!next.Valid||elapsedMs<250||elapsedMs>3000)return false;
            double x=next.X-previous.X,y=next.Y-previous.Y,z=next.Z-previous.Z;
            double horizontal=Math.Sqrt(x*x+y*y),distance=Math.Sqrt(x*x+y*y+z*z),seconds=elapsedMs/1000d;
            // A small replication tolerance is bounded; discontinuities never earn fare.
            if(distance>MaxMetersPerSecond*seconds+2)return false;
            if(distance>=.25)total=(int)Math.Round(distance*100,MidpointRounding.AwayFromZero);
            if(distance<=MaxTaxiMetersPerSecond*seconds+2&&Math.Abs(z)<=MaxTaxiVerticalPerSecond*seconds+1)
                taxi=horizontal>=.25?(int)Math.Round(horizontal*100,MidpointRounding.AwayFromZero):0;
            return true;
        }
        public static void AddTotal(ref uint centimeters,ref int mileage,int distance)
        {
            if(distance<=0)return;
            uint after=(uint)Math.Min(uint.MaxValue,(ulong)centimeters+(uint)distance);
            long units=after/CentimetersPerKm-centimeters/CentimetersPerKm;
            centimeters=after;
            mileage=(int)Math.Min(int.MaxValue,(long)Math.Max(0,mileage)+units);
        }
        public static int ConsumeFare(ref int remainder,int distance)
        {
            if(distance<0||distance>3*CentimetersPerKm||remainder<0||remainder>=CentimetersPerKm){remainder=0;return 0;}
            int sum=remainder+distance;
            int units=sum/CentimetersPerKm;
            remainder=sum%CentimetersPerKm;
            return units;
        }
        public static bool TryFarePrice(int kilometers,out int price)
        {
            price=0;
            if(kilometers<1||kilometers>3)return false;
            price=kilometers*TaxiPricePerKm;
            return true;
        }
    }
}
