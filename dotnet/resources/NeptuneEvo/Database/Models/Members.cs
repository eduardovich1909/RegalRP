using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class Members
    {
        private static readonly nLog Log = new nLog("Database.Members");
                
        private static volatile bool IsFlushing;
        public static bool HasPending => IsFlushing || Fractions.Manager.AllMembers.Values.Any(m => m.Any(x => x.IsSave)) || Organizations.Manager.AllMembers.Values.Any(m => m.Any(x => x.IsSave));
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult());
            thread.IsBackground = true;
            thread.Name = "MembersSave";
            thread.Start();
        }
        private static async Task Worker()
        {
            while (true)
            {
                IsFlushing = true;
                try
                {
                    await using var db = new ServerBD("MainDB");
                    
                    foreach (var fractionId in Fractions.Manager.AllMembers.Keys.ToList())
                    {
                        foreach (var fractionData in Fractions.Manager.AllMembers[fractionId].ToList())
                        {
                            if (!fractionData.IsSave)
                                continue;

                            await fractionData.Save(db);
                        }
                    }

                    foreach (var orgId in Organizations.Manager.AllMembers.Keys.ToList())
                    {
                        foreach (var organizationData in Organizations.Manager.AllMembers[orgId].ToList())
                        {
                            if (!organizationData.IsSave)
                                continue;

                            await organizationData.Save(db);
                        }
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