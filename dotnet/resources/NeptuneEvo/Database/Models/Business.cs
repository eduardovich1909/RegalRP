using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class Business
    {
        private static readonly nLog Log = new nLog("Database.Business");
                
        private static volatile bool IsFlushing;
        public static bool HasPending => IsFlushing || Businesses.History.Repository.IsCountInsertHistory() || Core.BusinessManager.BizList.Values.Any(b => b.IsSave);
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult());
            thread.IsBackground = true;
            thread.Name = "BusinessSave";
            thread.Start();
        }
        private static async Task Worker()
        {
            while (true)
            {
                IsFlushing = true;
                try
                {
                    var businessId = Core.BusinessManager.BizList
                        .Where(b => b.Value.IsSave)
                        .Select(b => b.Key)
                        .ToList();
                
                    if (Businesses.History.Repository.IsCountInsertHistory() || businessId.Count > 0)
                    {
                        await using var db = new ServerBD("MainDB"); //В отдельном потоке

                        await Businesses.History.Repository.InsertHistory(db);

                        foreach (var id in businessId)
                            await Core.BusinessManager.BizList[id].Save(db);
                    }
                }
                catch (Exception e)
                {
                    Debugs.Repository.Exception(e);
                }

                finally { IsFlushing = false; }
                await Task.Delay(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            }
        }
    }
}