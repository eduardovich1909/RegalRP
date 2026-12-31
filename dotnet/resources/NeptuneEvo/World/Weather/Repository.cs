using System;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.World.Weather.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.World.Weather
{
    public class Repository
    {
        private static readonly object Gate=new object();
        private static WeatherSchedule schedule;
        private static int publishedCondition=-1;
        private static long revision;
        public static string WeatherJson="[]";
        public static string ForecastJson="null";
        public static long NextTime=0;

        public static void Init(int defaultWeather,int hour,int minute)
        {
            // Caller's hour/minute came from DateTime.Now. Use one authoritative
            // DateTimeOffset to keep wall-clock, date and UTC endpoint consistent.
            lock(Gate)
            {
                var now=DateTimeOffset.UtcNow;
                schedule=new WeatherSchedule(now,TimeZoneInfo.Local,defaultWeather,new Random());
                NextTime=schedule.Next.Start.ToUnixTimeSeconds();
                if(WeatherSchedule.IsSnow(schedule.Current.Id))NAPI.World.SetWeather(GTANetworkAPI.Weather.XMAS);
                RefreshPayloads(now);
                publishedCondition=schedule.EffectiveCondition(now);
            }
        }

        private static void RefreshPayloads(DateTimeOffset now)
        {
            // Retain the old compact array projection for legacy phone callers. The
            // new forecast payload is bounded (current + 12 slots + 7 day summaries).
            WeatherJson=JsonConvert.SerializeObject(schedule.Slots.Take(8).Select(slot=>
            {
                var local=schedule.Local(slot.Start);
                return new[]{slot.Id,local.Hour,local.Minute,slot.Temperature};
            }));
            ForecastJson=JsonConvert.SerializeObject(schedule.Snapshot(now,++revision));
        }

        private static object WireUnix(long seconds)=>seconds>=int.MinValue&&seconds<=int.MaxValue?(object)(int)seconds:seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static void PublishPhone(DateTimeOffset now)
        {
            RefreshPayloads(now);
            publishedCondition=schedule.EffectiveCondition(now);
            Trigger.ClientEventForAll("client.phone.weatherSnapshot",ForecastJson);
        }

        private static void ApplyGroundSnow(int previous,int current)
        {
            // Preserve snow coverage for all winter ids; never let a scheduled
            // transition overwrite an active administrator's custom weather.
            if(WeatherSchedule.IsSnow(current))NAPI.World.SetWeather(GTANetworkAPI.Weather.XMAS);
            else if(WeatherSchedule.IsSnow(previous))NAPI.World.SetWeather(GTANetworkAPI.Weather.CLEAR);
        }

        private static bool AdvanceBoundary(DateTimeOffset now)
        {
            int previous=schedule.Current.Id;
            if(!schedule.Advance(now))return false;
            NextTime=schedule.Next.Start.ToUnixTimeSeconds();
            if(schedule.CustomWeather<0)ApplyGroundSnow(previous,schedule.Current.Id);
            Trigger.ClientEventForAll("SetWeather",schedule.Current.Id,schedule.Next.Id,WireUnix(NextTime),WireUnix(now.ToUnixTimeSeconds()));
            return true;
        }

        public static void Set()
        {
            lock(Gate)
            {
                if(schedule==null)return;
                var now=DateTimeOffset.UtcNow;
                if(AdvanceBoundary(now))PublishPhone(now);
                else if(publishedCondition!=schedule.EffectiveCondition(now))
                {
                    // The client uses the nearer native transition endpoint. Reflect
                    // that same visible condition in the open phone without changing
                    // the half-hour temperature reading or re-rolling the forecast.
                    PublishPhone(now);
                }
            }
        }

        public static bool Update(int weatherId)
        {
            lock(Gate)
            {
                if(schedule==null||weatherId < -1 || weatherId > 14)return false;
                if(weatherId==-1&&schedule.CustomWeather==-1)return false;
                var now=DateTimeOffset.UtcNow;
                AdvanceBoundary(now);
                int previous=schedule.CustomWeather>=0?schedule.CustomWeather:schedule.Current.Id;
                schedule.SetOverride(weatherId);
                int current=weatherId>=0?weatherId:schedule.Current.Id;
                ApplyGroundSnow(previous,current);
                Trigger.ClientEventForAll("SetWeatherCMD",weatherId);
                PublishPhone(now);
                return true;
            }
        }

        public static void SendPhoneSnapshot(ExtPlayer player)
        {
            lock(Gate)
            {
                if(schedule==null)return;
                // Send the latest published server projection atomically. The next
                // scheduler tick will advance every connected phone if a boundary is due.
                Trigger.ClientEvent(player,"client.phone.initWeather",WeatherJson);
                Trigger.ClientEvent(player,"client.phone.weatherSnapshot",ForecastJson);
            }
        }

        public static void Init(ExtPlayer player)
        {
            lock(Gate)
            {
                Trigger.ClientEvent(player,"DateTime",JsonConvert.SerializeObject(Main.ServerDateTime));
                if(schedule==null)return;
                if(schedule.CustomWeather>=0)Trigger.ClientEvent(player,"SetWeatherCMD",schedule.CustomWeather);
                Trigger.ClientEvent(player,"SetWeather",schedule.Current.Id,schedule.Next.Id,WireUnix(NextTime),WireUnix(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            }
        }
    }
}
