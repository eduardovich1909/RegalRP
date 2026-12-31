using System;
using System.Linq;
using NeptuneEvo.Handles;
using NeptuneEvo.Players.Phone.Recents.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.Players.Phone.Recents
{
    public class Repository
    {
        private static int MaxRecent = 35;
        
        public static void Add(ExtPlayer player, int number, bool isCall, DateTime time, int duration = -1)
        {
            var phoneData = player.getPhoneData();
            if (phoneData == null || phoneData.Recents == null) 
                return;

            var recent = phoneData.Recents.FirstOrDefault(r => r.Number == number);
            if (recent != null)
                phoneData.Recents.Remove(recent);
            
            phoneData.Recents.Add(new RecentsData
            {
                Number = number,
                IsCall = isCall,
                Time = time,
                Duration = duration
            });

            if (phoneData.Recents.Count > MaxRecent)
                phoneData.Recents.RemoveAt(0);
            
            Trigger.ClientEvent(player,"client.phone.addRecent", number, isCall, JsonConvert.SerializeObject(time), duration);
        }
        
        private static RecentsData FindPending(ExtPlayer player, int number, DateTime startedAt)
        {
            if (player == null || !player.Exists || number <= 0 || startedAt == default) return null;
            var phoneData = player.getPhoneData();
            return phoneData?.Recents?.LastOrDefault(r => r.Number == number && r.Time == startedAt && r.Duration == -1);
        }

        public static void UpdateEnd(ExtPlayer player, int number, DateTime startedAt)
        {
            var recent = FindPending(player, number, startedAt);
            if (recent == null) return;
            recent.Duration = 0;
            Trigger.ClientEvent(player, "client.phone.updateRecent", number, JsonConvert.SerializeObject(startedAt), 0);
        }

        public static void UpdateConfirm(ExtPlayer player, int number, DateTime startedAt, DateTime time)
        {
            var recent = FindPending(player, number, startedAt);
            if (recent == null) return;
            var seconds = (time - startedAt).TotalSeconds;
            if (seconds < 0 || seconds > int.MaxValue) return;
            var duration = Math.Max(1, Convert.ToInt32(seconds));
            recent.Duration = duration;
            Trigger.ClientEvent(player, "client.phone.updateRecent", number, JsonConvert.SerializeObject(startedAt), duration);
        }

        public static void Clear(ExtPlayer player)
        {
            var phoneData = player.getPhoneData();
            if (phoneData == null) 
                return;

            phoneData.Recents.Clear();
        }
    }
}