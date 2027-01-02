using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Handles;
using NeptuneEvo.Character;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Businesses.History
{
    public class Repository
    {
        private static readonly NeptuneEvo.Database.RetryFifo<Businesshistories> InsertHistoryList = new NeptuneEvo.Database.RetryFifo<Businesshistories>();
        private static readonly nLog Log = new nLog("Businesses.History.Repository");
        
        public static void AddHistory(int uuid, int bizId, string itemName, int cost)
        {
            InsertHistoryList.Add(new Businesshistories
            {
                Uuid = uuid,
                Bizid = bizId,
                Item = NeptuneEvo.Database.LogStatement.Text(itemName, 50),
                Price = cost,
                Date = DateTime.Now
            });
        }

        public static bool IsCountInsertHistory() => InsertHistoryList.Count > 0;

        public static async Task<bool> InsertHistory(ServerBD db)
        {
            try { return await InsertHistoryList.DrainAsync(async row => await db.InsertAsync(row) == 1); }
            catch (Exception e) { Log.Write($"Business history persistence failed: {e.GetType().Name}", nLog.Type.Error); return false; }
        }

        private static int MaxHistoryTime = 30;

        public static async void GetHistory(ExtPlayer player, int bizId,int actor=0,int request=0)
        {
            
            try
            {
                await using var db = new ServerBD("MainDB");//В отдельном потоке

                var historyList = await db.Businesshistory
                    .Where(bh => bh.Bizid == bizId && bh.Date >= DateTime.Now.Subtract(new TimeSpan(MaxHistoryTime, 0, 0, 0)))
                    .OrderByDescending(bh => bh.Autoid)
                    .Select(bh => new
                    {
                        bh.Item,
                        bh.Uuid,
                        bh.Date,
                        bh.Price
                    })
                    .ToListAsync();

                var historyChart = new List<List<object>>();
                var historyProductsList = new List<List<List<object>>>();
                var historyUsersList = new List<List<List<object>>>();

                for (int i = 0; i < MaxHistoryTime; i++)
                {
                    var time = DateTime.Now;
                    time = new DateTime(time.Year, time.Month, time.Day, 0, 0, 0).Subtract(new TimeSpan(i, 0, 0, 0));
          
                    var historyTime = $"{time.Day}.{time.Month}";

                    var historyProductCount = historyList
                        .Where(hl => hl.Date.Day == time.Day && hl.Date.Month == time.Month && hl.Date.Year == time.Year)
                        .Sum(hl => hl.Price);

                    historyChart.Add(new List<object>
                    {
                        historyTime,
                        historyProductCount
                    });

                    if (i == 0/* || i == 6 || i == 29*/)
                    {
                        var historyProducts = historyList
                            .Where(hl => hl.Date >= time)
                            .GroupBy(hl => hl.Item)
                            .Select(hl => new List<object>
                            {
                                hl.Key,
                                hl.Sum(v => v.Price)
                            })
                            .OrderByDescending(h => h[1])
                            .ToList();

                        historyProductsList.Add(historyProducts);

                        var historyUsers = historyList
                            .Where(hl => hl.Date >= time)
                            .GroupBy(hl => hl.Uuid)
                            .Select(hl => new List<object>
                            {
                                hl.Key,
                                hl.Sum(v => v.Price)
                            })
                            .OrderByDescending(h => h[1])
                            .ToList();

                        historyUsersList.Add(historyUsers);
                    }
                }
                            
                var session=player.GetSessionData();var character=player.GetCharacterData();
                if(session==null||character==null||!session.IsConnect||!character.IsSpawned||!ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player)||!character.BizIDs.Contains(bizId)||session.SelectData.SelectedBiz!=bizId||session.SelectData.TabletPropertyRequest!=request||(request>0&&character.UUID!=actor)||!Core.BusinessManager.BizList.TryGetValue(bizId,out var biz)||biz.IsDeleted||biz.Owner!=player.Name)return;
                Trigger.ClientEvent(player, "client.phone.business.initStats", JsonConvert.SerializeObject(historyChart), JsonConvert.SerializeObject(historyProductsList), JsonConvert.SerializeObject(historyUsersList),bizId,actor,request);
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
        }
    }
}