using System;
using System.Threading;
using System.Threading.Tasks;
using Database;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class GameLog
    {
        private static readonly nLog Log = new nLog("Database.GameLog");
                
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult());
            thread.IsBackground = true;
            thread.Name = "GameLog";
            thread.Start();
        }
        private static async Task Worker()
        {
            while (true)
            {
                
                await Core.GameLog.Save();
                
                await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
        }
    }
}