using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class Bank
    {
        private static readonly nLog Log = new nLog("Database.Bank");
                
        private static volatile bool IsFlushing;
        public static bool HasPending => IsFlushing || DellList.Count > 0 || MoneySystem.Bank.Accounts.Values.Any(b => b.IsSave);
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult());
            thread.IsBackground = true;
            thread.Name = "BankSave";
            thread.Start();
        }
        private static async Task Worker()
        {
            while (true)
            {
                IsFlushing = true;
                try
                {
                    var banks = MoneySystem.Bank.Accounts
                        .Where(b => b.Value.IsSave)
                        .Select(b => b.Key)
                        .ToList();

                    var dellList = DellList.Snapshot();

                    if (banks.Count > 0 || dellList.Length > 0)
                    {
                        await using var db = new ServerBD("MainDB");//В отдельном потоке 

                        foreach (var bankId in banks)
                            await MoneySystem.Bank.Save(db, bankId);

                        //
                    
                        foreach (var entry in dellList)
                        {
                            try
                            {
                                await db.Money.Where(m => m.Id == entry.Key).DeleteAsync();
                                DellList.Acknowledge(entry);
                            }
                            catch (Exception e) { Log.Write($"Bank deletion failed: {e.GetType().Name}", nLog.Type.Error); }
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

        //Dell
        private static readonly LatestWrites<int, bool> DellList = new LatestWrites<int, bool>();

        public static void OnDell(int id) { if (id > 0) DellList.Put(id, true); }

    }
}