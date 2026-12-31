using System;
using Newtonsoft.Json;

namespace NeptuneEvo.Players.Phone.Settings.Models
{
    public class SettingsData
    {
        public string Avatar;
        private string wallpaper = "cloud/img/iphone/wallpapers/1.svg";
        public string Wallpaper
        {
            get => wallpaper;
            set
            {
                const string prefix="cloud/img/iphone/wallpapers/";
                wallpaper=prefix+"1.svg";
                if(string.IsNullOrWhiteSpace(value))return;
                int index=value.IndexOf(prefix,StringComparison.OrdinalIgnoreCase);
                if(index<0)return;
                string file=value.Substring(index+prefix.Length);
                int dot=file.LastIndexOf('.');
                if(dot>0&&int.TryParse(file.Substring(0,dot),out int id)&&id>=1&&id<=7)
                    wallpaper=prefix+id+".svg";
            }
        }
        private int brightness = 100;
        public int Brightness { get => brightness; set => brightness = Math.Max(30, Math.Min(100,value)); }
        public bool DoNotDisturb { get; set; }
        public int BellId = 0;
        public int SmsId = 0;
        public bool IsAir = false;
        public DateTime IsAirAntiFlood = DateTime.Now;
        public DateTime SimUpdateAntiFlood = DateTime.Now;
        public bool ForbesVisible = false;
    }
}