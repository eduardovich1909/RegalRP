using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.World.Weather.Models
{
    // One monotonically dated timeline drives the game and the telephone.
    // TimeZoneInfo is explicit so calendar grouping never depends on the player's machine.
    internal sealed class WeatherSlot
    {
        internal readonly DateTimeOffset Start;
        internal readonly int Id;
        internal readonly int Temperature;
        internal WeatherSlot(DateTimeOffset start, int id, int temperature)
        { Start=start.ToUniversalTime(); Id=id; Temperature=temperature; }
    }

    internal sealed class WeatherSchedule
    {
        internal static readonly TimeSpan Interval=TimeSpan.FromMinutes(30);
        private readonly TimeZoneInfo zone;
        private readonly Random random;
        private readonly List<WeatherSlot> slots=new List<WeatherSlot>();
        private readonly List<WeatherSlot> observed=new List<WeatherSlot>();
        // A scheduled slot interrupted by an administrator or a clock gap is not an observation.
        private bool currentUninterrupted;
        private DateTimeOffset coverageStarted;
        private int customWeather=-1;
        internal int CustomWeather=>customWeather;
        internal WeatherSlot Current=>slots[0];
        internal WeatherSlot Next=>slots[1];
        internal IReadOnlyList<WeatherSlot> Slots=>slots;
        internal DateTimeOffset Local(DateTimeOffset value)=>TimeZoneInfo.ConvertTime(value,zone);

        private static readonly Dictionary<int,int[]> Transitions=new Dictionary<int,int[]>
        {
            [0]=new[]{1,2,3,5,4}, [1]=new[]{0,2,3,5,4}, [2]=new[]{1,5,6,7,4},
            [3]=new[]{0,1,2,3,4}, [4]=new[]{1,2,3,5}, [5]=new[]{1,2,3,4,5},
            [6]=new[]{8,4,2}, [7]=new[]{8,4,2}, [8]=new[]{1,3,2},
            [10]=new[]{11,12}, [11]=new[]{10,12}, [12]=new[]{10,11}, [13]=new[]{13}
        };
        private static readonly Dictionary<int,(int min,int max)> Temperatures=new Dictionary<int,(int,int)>
        {
            [0]=(24,30),[1]=(23,29),[2]=(22,27),[3]=(22,27),[4]=(21,26),[5]=(20,25),
            [6]=(19,24),[7]=(18,23),[8]=(20,22),[10]=(13,18),[11]=(12,17),[12]=(11,16),[13]=(10,15)
        };
        private static int Weight(int id)=> id==3||id==4?250:id==6||id==7?150:1500;
        internal static bool IsSnow(int id)=>id>=10&&id<=13;
        internal static bool Allows(int from,int to)=>Transitions.TryGetValue(from,out var choices)&&choices.Contains(to);
        internal static bool ValidTemperature(int id,int temperature)=>Temperatures.TryGetValue(id,out var range)&&temperature>=range.min&&temperature<range.max;

        internal WeatherSchedule(DateTimeOffset now, TimeZoneInfo zone, int seed, Random random)
        {
            this.zone=zone??throw new ArgumentNullException(nameof(zone));
            this.random=random??throw new ArgumentNullException(nameof(random));
            Reset(now,seed);
        }

        // Floor in the server's wall clock, keeping its actual offset on an ambiguous DST hour.
        internal DateTimeOffset Floor(DateTimeOffset now)
        {
            var local=Local(now);
            return new DateTimeOffset(local.Year,local.Month,local.Day,local.Hour,local.Minute/30*30,0,local.Offset).ToUniversalTime();
        }
        private DateTimeOffset Midnight(DateTime localDate)
        {
            var date=DateTime.SpecifyKind(localDate.Date,DateTimeKind.Unspecified);
            while(zone.IsInvalidTime(date))date=date.AddMinutes(1);
            // At a repeated midnight use the earliest occurrence; UTC ordering stays monotonic.
            var offset=zone.IsAmbiguousTime(date)?zone.GetAmbiguousTimeOffsets(date).Max():zone.GetUtcOffset(date);
            return new DateTimeOffset(date,offset).ToUniversalTime();
        }

        private WeatherSlot Generate(DateTimeOffset start,int previous)
        {
            if(!Transitions.TryGetValue(previous,out var choices))choices=Transitions[1];
            // Preserve the configured transition weights; use one RNG per schedule, not per slot.
            var ticket=random.Next(choices.Sum(Weight));
            int next=choices[choices.Length-1];
            foreach(int id in choices){ticket-=Weight(id);if(ticket<0){next=id;break;}}
            var range=Temperatures[next];
            return new WeatherSlot(start,next,random.Next(range.min,range.max));
        }
        private void Reset(DateTimeOffset now,int previous)
        {
            slots.Clear();
            observed.Clear();
            coverageStarted=now.ToUniversalTime();
            slots.Add(Generate(Floor(now),previous));
            currentUninterrupted=customWeather<0;
            Fill(now);
        }
        private void Fill(DateTimeOffset now)
        {
            var end=Midnight(Local(now).Date.AddDays(7));
            // Include the endpoint after the published calendar horizon as a transition target.
            while(slots.Count<8||slots[slots.Count-1].Start<end)
            {
                var last=slots[slots.Count-1];
                slots.Add(Generate(last.Start+Interval,last.Id));
            }
        }

        // Returns whether the authoritative boundary changed. Polling late, duplicate polls and
        // repeated/local DST hours do not silently freeze or create extra game transitions.
        internal bool Advance(DateTimeOffset now)
        {
            now=now.ToUniversalTime();
            if(now<Current.Start||now>=slots[slots.Count-1].Start)
            {
                var seed=Current.Id;
                Reset(now,seed);
                return true;
            }
            bool changed=false;
            if(now>=Next.Start)
            {
                // Only the previously active slot is observed. Skipped slots are never history.
                if(currentUninterrupted&&customWeather<0)observed.Add(Current);
                do { slots.RemoveAt(0); changed=true; } while(slots.Count>1&&now>=Next.Start);
                currentUninterrupted=customWeather<0;
            }
            var date=Local(now).Date;
            observed.RemoveAll(slot=>Local(slot.Start).Date!=date);
            Fill(now);
            return changed;
        }

        internal bool SetOverride(int id)
        {
            if(id < -1 || id > 14 || id == customWeather)return false;
            customWeather=id;
            currentUninterrupted=false;
            return true;
        }

        // Native engine blends between endpoints. The HUD uses the nearer endpoint for its
        // condition; temperature remains the current authoritative half-hour sample.
        internal int EffectiveCondition(DateTimeOffset now)
        {
            if(customWeather>=0)return customWeather;
            return now>=Current.Start+TimeSpan.FromMinutes(15)?Next.Id:Current.Id;
        }

        internal object Snapshot(DateTimeOffset now,long revision=1)
        {
            var today=Local(now).Date;
            var samples=observed.Concat(slots).Where(x=>Local(x.Start).Date>=today&&Local(x.Start).Date<today.AddDays(7))
                .GroupBy(x=>x.Start).Select(g=>g.First()).OrderBy(x=>x.Start).ToList();
            // The currently overridden slot is not a trusted temperature reading for today.
            if(customWeather>=0||!currentUninterrupted)samples.RemoveAll(x=>x.Start==Current.Start);
            var daily=new List<object>();
            for(int i=0;i<7;i++)
            {
                var date=today.AddDays(i);
                var day=samples.Where(x=>Local(x.Start).Date==date).ToList();
                if(day.Count==0)continue;
                var start=Midnight(date);
                var end=Midnight(date.AddDays(1));
                var expected=(int)Math.Ceiling((end-start).TotalMinutes/Interval.TotalMinutes);
                bool complete=coverageStarted<=start&&day.Count==expected&&day[0].Start>=start&&day[0].Start<start+Interval
                    &&day[day.Count-1].Start+Interval>=end
                    &&day.Zip(day.Skip(1),(a,b)=>b.Start-a.Start==Interval).All(x=>x);
                var representative=day.GroupBy(x=>x.Id).OrderByDescending(g=>g.Count()).First().Key;
                daily.Add(new{date=date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
                    weekday=(int)date.DayOfWeek, weatherId=representative,min=day.Min(x=>x.Temperature),
                    max=day.Max(x=>x.Temperature),complete,samples=day.Count});
            }
            var current=Local(now);
            return new {
                version=1, revision, serverUnix=now.ToUnixTimeSeconds(),
                today=today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
                overrideActive=customWeather>=0,
                current=new {weatherId=EffectiveCondition(now),hour=current.Hour,minute=current.Minute,
                    temp=customWeather>=0?(int?)null:Current.Temperature},
                slots=slots.Skip(1).Take(12).Select(s=>new{start=s.Start.ToUnixTimeSeconds(),weatherId=s.Id,
                    hour=Local(s.Start).Hour,minute=Local(s.Start).Minute,temp=s.Temperature}).ToArray(),
                days=daily
            };
        }
    }
}
