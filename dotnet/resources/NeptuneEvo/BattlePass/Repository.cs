using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Database;
using GTANetworkAPI;
using LinqToDB;
using Localization;
using NeptuneEvo.Accounts;
using NeptuneEvo.BattlePass.Models;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Events;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Phone.Messages.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.BattlePass
{
    public class Repository : Script
    {
        private static readonly nLog Log = new nLog("BattlePass.Repository");
        
        private static int MaxCountTasks = 3;
        
        private static SeasonId SeasonId = SeasonId.Four;
        
        private static List<BattlePassTask> BattlePassTask = Season4Models.Repository.BattlePassTask;

        private static List<BattlePassReward> BattlePassAwards = Season4Models.Repository.BattlePassAwards;
        
        private static List<BattlePassReward> BattlePassAwardsPremium = Season4Models.Repository.BattlePassAwardsPremium;
        
        public static readonly int PricePremium = 19999;

        public static async void Init()
        {
            await using var db = new ConfigBD("ConfigDB");


            /*foreach (var item in BattlePassTask)
            {
                db.Insert(new BpTasks
                {
                    Id = item.Id,
                    Money = item.MissionMoney,
                });
            }
            
            
            foreach (var item in BattlePassAwards)
            {
                db.Insert(new BpAwards
                {
                    Id = item.Id,
                    Type = (sbyte)item.Type,
                    ItemId = item.ItemId,
                    Count = item.Count,
                    Data = item.Data,
                    Gender = (sbyte)item.Gender,
                });
            }
            
            foreach (var item in BattlePassAwardsPremium)
            {
                db.Insert(new BpAwardsPremiums
                {
                    Id = item.Id,
                    Type = (sbyte)item.Type,
                    ItemId = item.ItemId,
                    Count = item.Count,
                    Data = item.Data,
                    Gender = (sbyte)item.Gender,
                });
            }*/


            var bpTask = await db.Bptask
                .ToListAsync();

            foreach (var item in bpTask)
            {
                var id = Convert.ToInt32(item.Id);
                var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == id);
                
                if (battlePassTask == null)
                    continue;
                battlePassTask.MissionMoney = Convert.ToInt32(item.Money);
            }

            //

            var bpAwards = await db.Bpawards
                .ToListAsync();

            foreach (var item in bpAwards)
            {
                var id = Convert.ToInt32(item.Id);
                var gender = (BattlePassRewardGender) Convert.ToInt32(item.Gender);

                var bpAward = BattlePassAwards
                    .FirstOrDefault(a => a.Id == id && a.Gender == gender);
                
                if (bpAward == null)
                    continue;
                
                bpAward.Type = (BattlePassRewardType) Convert.ToInt32(item.Type);
                bpAward.ItemId = Convert.ToInt32(item.ItemId);
                bpAward.Count = Convert.ToInt32(item.Count);
                bpAward.Data = item.Data;
            }

            //

            var bpAwardsPremium = await db.Bpawardspremium
                .ToListAsync();

            foreach (var item in bpAwardsPremium)
            {
                
                var id = Convert.ToInt32(item.Id);
                var gender = (BattlePassRewardGender) Convert.ToInt32(item.Gender);

                var bpAwardPremium = BattlePassAwardsPremium
                    .FirstOrDefault(a => a.Id == id && a.Gender == gender);
                
                if (bpAwardPremium == null)
                    continue;
                
                bpAwardPremium.Type = (BattlePassRewardType) Convert.ToInt32(item.Type);
                bpAwardPremium.ItemId = Convert.ToInt32(item.ItemId);
                bpAwardPremium.Count = Convert.ToInt32(item.Count);
                bpAwardPremium.Data = item.Data;
            }

            /*foreach (var rouletteItem in rouletteList)
            {
                var rouletteCaseData = RouletteCasesData
                    .FirstOrDefault(r => r.ItemId == (ItemId) rouletteItem.CaseId);
                
                if (rouletteCaseData == null)
                    continue;
                
                //RouletteItemData(int Id, string Name, int ValueMin, int ValueMax, int ReturnRB, int Percent, RouletteColor Color = RouletteColor.Blue, bool IsChatMessage = false, bool IsHudMessage = false, ItemId ItemId = ItemId.Debug, string ItemData = "")
                rouletteCaseData.RouletteItemsData.Add(new RouletteItemData(
                    (int) rouletteItem.Id,
                    rouletteItem.Name,
                    (int) rouletteItem.ValueMin,
                    (int) rouletteItem.ValueMax,
                    (int) rouletteItem.ReturnRB,
                    (int) rouletteItem.Percent,
                    (RouletteColor) rouletteItem.Color,
                    rouletteItem.IsChatMessage,
                    rouletteItem.IsHudMessage,
                    (ItemId) rouletteItem.ItemId,
                    rouletteItem.ItemData
                ));
                
            }*/


            /*var index = 0;
            foreach (var rouletteCaseData in RouletteCasesData1)
            {
                foreach (var rouletteItemData in rouletteCaseData.RouletteItemsData)
                {
                    db.InsertAsync(new Roulettes
                    {
                        CaseId = (int)index,
                        Id = rouletteItemData.Id,
                        Name = rouletteItemData.Name,
                        ValueMin = rouletteItemData.ValueMin,
                        ValueMax = rouletteItemData.ValueMax,
                        ReturnRB = rouletteItemData.ReturnRB,
                        Percent = rouletteItemData.Count,
                        Color = (int)rouletteItemData.Color,
                        IsChatMessage = rouletteItemData.IsChatMessage,
                        IsHudMessage = rouletteItemData.IsHudMessage,
                        ItemId = (short)rouletteItemData.ItemId,
                        ItemData = rouletteItemData.ItemData,

                    });
                }
                index++;
            }*/

        }
        
        
        public static async Task<BattlePassData> Load(ServerBD db, int uuid)
        {
            var battlePassData = new BattlePassData();
            
            try
            {
                var battlePass = await db.Battlepass
                    .Where(bt => bt.UserId == uuid && bt.SeasonId == (sbyte) SeasonId)
                    .FirstOrDefaultAsync();

                if (battlePass == null)
                {
                    await db.InsertAsync(new Battlepasses
                    {
                        UserId = uuid,
                        SeasonId = (sbyte) SeasonId,
                        TasksDay = JsonConvert.SerializeObject(new List<BattlePassTasks>()),
                        TasksWeek = JsonConvert.SerializeObject(new List<BattlePassTasks>()),
                        Lvl = 0,
                        Exp = 0,
                        IsPremium = false,
                        TookReward = JsonConvert.SerializeObject(new List<int>()),
                        TookRewardPremium = JsonConvert.SerializeObject(new List<int>()),
                        Time = 0
                    });
                }
                else
                {
                    battlePassData.TasksDay = JsonConvert.DeserializeObject<List<BattlePassTasks>>(battlePass.TasksDay);
                    battlePassData.TasksWeek = JsonConvert.DeserializeObject<List<BattlePassTasks>>(battlePass.TasksWeek);
                    battlePassData.Lvl = battlePass.Lvl;
                    
                    if (battlePassData.Lvl != MaxLvl && IsMaxLvl (battlePassData.Lvl))
                        battlePassData.Lvl = MaxLvl;
                    
                    battlePassData.Exp = battlePass.Exp;
                    battlePassData.IsPremium = battlePass.IsPremium;
                    battlePassData.TookReward = JsonConvert.DeserializeObject<List<int>>(battlePass.TookReward);
                    battlePassData.TookRewardPremium = JsonConvert.DeserializeObject<List<int>>(battlePass.TookRewardPremium);
                    battlePassData.Time = battlePass.Time;
                }
            }
            catch (Exception e)
            {
                Log.Write($"Load Exception: {e.ToString()}");
            }

            return battlePassData;
        }
        
        public static async Task Save(ServerBD db, ExtPlayer player, int uuid)
        {
            try
            {
                if (player.GetCharacterData()?.UUID != uuid)
                    return;

                var battlePassData = player.BattlePassData;

                if (battlePassData != null)
                {
                    await db.Battlepass
                        .Where(bt => bt.UserId == uuid && bt.SeasonId == (sbyte) SeasonId)
                        .Set(bt => bt.TasksDay, JsonConvert.SerializeObject (battlePassData.TasksDay))
                        .Set(bt => bt.TasksWeek, JsonConvert.SerializeObject (battlePassData.TasksWeek))
                        .Set(bt => bt.Lvl, battlePassData.Lvl)
                        .Set(bt => bt.Exp, battlePassData.Exp)
                        .Set(bt => bt.IsPremium, battlePassData.IsPremium)
                        // Receipt lists are owned by BattlePassClaimStore.
                        // A delayed save must never overwrite a committed claim.
                        .Set(bt => bt.Time, battlePassData.Time)
                        .UpdateAsync();    
                }
            }
            catch (Exception e)
            {
                Log.Write($"Save Exception: {e.ToString()}");
            }
        }
        [Command("bt")]
        public static void CMD_t1(ExtPlayer player)
        {
            try
            {
                if (!NeptuneEvo.Functions.DeveloperAccess.CanUse(player)) return;
                Open(player, false);
            }
            catch (Exception e)
            {
                Log.Write($"CMD_t1 Exception: {e.ToString()}");
            }
        }
        [Command("bttest")]
        public static void CMD_bttest(ExtPlayer player)
        {
            try
            {
                if (!NeptuneEvo.Functions.DeveloperAccess.CanUse(player)) return;
                var battlePassData = player.BattlePassData;
                var tasks = new List<BattlePassTasks>();
                
                foreach (var data in BattlePassTask.Where(x=>!RetiredBlackMarketMission.IsRetired(x.Id)))
                {
                    var battlePassTasks = new BattlePassTasks
                    {
                        Index = data.Id,
                        Count = 0,
                    };
                    tasks.Add(battlePassTasks);
                }

                battlePassData.TasksDay = tasks;
            }
            catch (Exception e)
            {
                Log.Write($"CMD_t1 Exception: {e.ToString()}");
            }
        }

        [RemoteEvent("server.battlepass.f2.load")]
        public static void LoadF2(ExtPlayer player, int request, int actor)
            => ReadF2(player, request, actor, true);

        [RemoteEvent("server.battlepass.f2.prewarm")]
        public static void PrewarmF2(ExtPlayer player, int request, int actor)
            => ReadF2(player, request, actor, false);

        private static void ReadF2(ExtPlayer player, int request, int actor, bool authorizeClaim)
        {
            void Error()
            {
                if (player.Exists)
                {
                    if (authorizeClaim) Trigger.ClientEvent(player, "client.battlepass.f2.error", request);
                    else Trigger.ClientEvent(player, "client.battlepass.f2.prewarm.error", request, actor);
                }
            }
            if (player == null || !player.Exists || request <= 0 || actor <= 0) return;
            try
            {
                var session = player.GetSessionData();
                var account = player.GetAccountData();
                var character = player.GetCharacterData();
                if (session == null || account == null || character == null || actor != character.UUID ||
                    !session.IsConnect || !session.LoggedIn || !character.IsSpawned ||
                    !ReferenceEquals(Main.GetPlayerByUUID(actor), player) ||
                    !(authorizeClaim ? session.BattlePassF2Requests : session.BattlePassF2PrewarmRequests).TryStart(Environment.TickCount64, out _))
                {
                    Error();
                    return;
                }
                lock (Character.Change.Repository.Gate)
                {
                    if (!player.Exists || !ReferenceEquals(player.GetSessionData(), session) ||
                        !ReferenceEquals(player.GetAccountData(), account) || !ReferenceEquals(player.GetCharacterData(), character) ||
                        !session.IsConnect || !session.LoggedIn || !character.IsSpawned || character.UUID != actor ||
                        !ReferenceEquals(Main.GetPlayerByUUID(actor), player))
                    {
                        Error();
                        return;
                    }
                    if (authorizeClaim) session.BattlePassF2ClaimScope.Clear();
                    if (SeasonId == SeasonId.Close)
                    {
                        Trigger.ClientEvent(player, authorizeClaim ? "client.battlepass.f2.closed" : "client.battlepass.f2.prewarm.closed", request, actor);
                        return;
                    }
                    var data = F2Snapshot.Build(actor, SeasonId, character.Gender, player.BattlePassData,
                        player.MissionData, BattlePassAwards, BattlePassAwardsPremium, BattlePassTask,
                        MaxExp, MaxLvl, MaxTime, TimeExp, OneMissionExp, id => isActiveBox(player, id));
                    var raw = JsonConvert.SerializeObject(data);
                    if (authorizeClaim)
                        Trigger.ClientEvent(player, "client.battlepass.f2.result", request, actor, raw,
                            session.BattlePassF2ClaimScope.Issue(actor, (int)SeasonId, Environment.TickCount64), "");
                    else
                        Trigger.ClientEvent(player, "client.battlepass.f2.prewarm.result", request, actor, raw);
                }
            }
            catch (Exception e)
            {
                Log.Write($"LoadF2 Exception: {e}");
                Error();
            }
        }

        [RemoteEvent("server.battlepass.f2.claim")]
        public static void ClaimF2(ExtPlayer player, int request, int actor, int season, string token, int index, bool premium)
        {
            if(player==null||!player.Exists||request<=0||actor<=0)return;
            try
            {
                var session=player.GetSessionData();
                var account=player.GetAccountData();
                var character=player.GetCharacterData();
                var progress=player.BattlePassData;
                bool Current()=>player.Exists&&session!=null&&account!=null&&character!=null&&progress!=null&&
                    ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetAccountData(),account)&&
                    ReferenceEquals(player.GetCharacterData(),character)&&ReferenceEquals(player.BattlePassData,progress)&&
                    session.IsConnect&&session.LoggedIn&&character.IsSpawned&&character.UUID==actor&&
                    ReferenceEquals(Main.GetPlayerByUUID(actor),player);
                lock(Character.Change.Repository.Gate)
                {
                    if(!Current()||season!=(int)SeasonId||SeasonId==SeasonId.Close||!session.BalanceWritesOpen||
                        !session.BattlePassF2ClaimRequests.TryStart(Environment.TickCount64,out _)||
                        !session.BattlePassF2ClaimScope.Consume(token,actor,season,Environment.TickCount64))
                    {
                        if(player.Exists)Trigger.ClientEvent(player,"client.battlepass.f2.error",request);
                        return;
                    }
                    var result=ClaimOne(player,index,premium,true);
                    if(!Current()||season!=(int)SeasonId)return;
                    if(result?.Unknown==true||result?.CachePublished==false||!session.BalanceWritesOpen)
                    {
                        Trigger.ClientEvent(player,"client.battlepass.f2.error",request);
                        Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,"Переподключитесь для синхронизации боевого пропуска.",5000);
                        return;
                    }
                    var data=F2Snapshot.Build(actor,SeasonId,character.Gender,progress,player.MissionData,
                        BattlePassAwards,BattlePassAwardsPremium,BattlePassTask,MaxExp,MaxLvl,MaxTime,TimeExp,OneMissionExp,id=>isActiveBox(player,id));
                    var outcome=result?.Applied==true?"applied":result?.Already==true?"already":"rejected";
                    Trigger.ClientEvent(player,"client.battlepass.f2.result",request,actor,JsonConvert.SerializeObject(data),
                        session.BattlePassF2ClaimScope.Issue(actor,season,Environment.TickCount64),outcome);
                }
            }
            catch(Exception e)
            {
                Log.Write($"ClaimF2 Exception: {e.GetType().Name}");
                if(player.Exists)Trigger.ClientEvent(player,"client.battlepass.f2.error",request);
            }
        }

        [RemoteEvent("server.battlepass.open")]
        public static void Open(ExtPlayer player, bool isInit)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            if (SeasonId == SeasonId.Close)
                return;
            
            var battlePassData = player.BattlePassData;
            
            var tasksDay = new List<Dictionary<string, object>>();

            foreach (var item in battlePassData.TasksDay)
            {
                var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == item.Index);
                if (battlePassTask == null)
                    continue;

                tasksDay.Add(new Dictionary<string, object>
                {
                    { "name", battlePassTask.Text },
                    { "count", item.Count },
                    { "maxCount", battlePassTask.Count },
                    { "exp", !item.IsDone ? battlePassTask.Exp : -1 },
                });
            }
            
            var tasksWeek = new List<Dictionary<string, object>>();

            foreach (var item in battlePassData.TasksWeek)
            {
                var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == item.Index);
                if (battlePassTask == null)
                    continue;
                tasksWeek.Add(new Dictionary<string, object>
                {
                    { "name", battlePassTask.Text },
                    { "count", item.Count },
                    { "maxCount", battlePassTask.Count },
                    { "exp", !item.IsDone ? battlePassTask.Exp : -1 },
                });
            }
            
            var awards = String.Empty;
            var awardsPremium = String.Empty;
            if (!isInit)
            {
                awards = JsonConvert.SerializeObject(BattlePassAwards.Where(bp => bp.Gender == BattlePassRewardGender.None || (bp.Gender == BattlePassRewardGender.Man && characterData.Gender) || (bp.Gender == BattlePassRewardGender.Woman && !characterData.Gender)));
                awardsPremium = JsonConvert.SerializeObject(BattlePassAwardsPremium.Where(bp => bp.Gender == BattlePassRewardGender.None || (bp.Gender == BattlePassRewardGender.Man && characterData.Gender) || (bp.Gender == BattlePassRewardGender.Woman && !characterData.Gender)));
            }
            
            //Миссии

            var missionData = player.MissionData;
            var missionsTask = String.Empty;
            if (!sessionData.IsInitMission)
            {
                missionsTask = GetMissionTasks(missionData.Tasks);
                
                sessionData.IsInitMission = true;
            }
                                                                                
            Trigger.ClientEvent(player, $"client.battlepass.show", 
                battlePassData.Lvl, 
                battlePassData.Exp, 
                battlePassData.IsPremium, 
                JsonConvert.SerializeObject(tasksDay), JsonConvert.SerializeObject(tasksWeek), 
                JsonConvert.SerializeObject(battlePassData.TookReward), JsonConvert.SerializeObject(battlePassData.TookRewardPremium),
                awards, awardsPremium,
                battlePassData.Time,
                //Миссии
                missionsTask,
                JsonConvert.SerializeObject(missionData.Tasks), missionData.Select);
        }


        private static string GetMissionTasks(List<MissionTasks> tasks)
        {
            var missionsTask = new List<Dictionary<string, object>>();

            foreach (var item in tasks)
            {
                var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == item.Index);
                if (battlePassTask == null)
                    continue;
                missionsTask.Add(new Dictionary<string, object>
                {
                    { "id", battlePassTask.Id },
                    { "name", battlePassTask.MissionName },
                    { "title", battlePassTask.MissionTitle },
                    { "descr", battlePassTask.Text },
                    { "maxCount", battlePassTask.Count },
                    { "money", battlePassTask.MissionMoney },
                    { "exp", Convert.ToInt32(battlePassTask.Exp / MissionExpDivide) },
                });
            }

            return JsonConvert.SerializeObject(missionsTask);
        }
        

        private static Dictionary<int, BattlePassRewardDiff> MissionSlotIdToDiff =
            new Dictionary<int, BattlePassRewardDiff>
            {
                {0, BattlePassRewardDiff.Easy},
                {1, BattlePassRewardDiff.Easy},
                {2, BattlePassRewardDiff.Easy},
                {3, BattlePassRewardDiff.Easy},
                {4, BattlePassRewardDiff.Easy},
                {5, BattlePassRewardDiff.Medium},
                {6, BattlePassRewardDiff.Easy},
                {7, BattlePassRewardDiff.Easy},
                {8, BattlePassRewardDiff.Easy},
                {9, BattlePassRewardDiff.Medium},
                {10, BattlePassRewardDiff.Easy},
                {11, BattlePassRewardDiff.Easy},
                {12, BattlePassRewardDiff.Medium},
                {13, BattlePassRewardDiff.Medium},
                {14, BattlePassRewardDiff.Hard},
                {15, BattlePassRewardDiff.Medium},
                {16, BattlePassRewardDiff.Medium},
                {17, BattlePassRewardDiff.Hard},
                {18, BattlePassRewardDiff.Hard},
                {19, BattlePassRewardDiff.Hard},
            };

        public static List<int> RandomTasks(List<BattlePassTasks> deleteTask, int maxCount, Dictionary<int, BattlePassRewardDiff> missionSlotIdToDiff = null)
        {
            if (deleteTask == null) return new List<int>();
            return MissionSelection.Draw(BattlePassTask.Where(x=>!RetiredBlackMarketMission.IsRetired(x.Id)), deleteTask.Select(x => x.Index),
                maxCount, missionSlotIdToDiff, new Random());
        }
        
        public static void UpdateDay(ExtPlayer player)
        {
            var missionData = player.GetMissionData();
            if (missionData == null)
                return;

            var battlePassData = player.BattlePassData;
            if (IsMaxLvl(battlePassData.Lvl))
            {
                UpdateMission(player);
                return;
            }

            var tasks = new List<BattlePassTasks>();
            var deleteTasks = battlePassData.TasksWeek.ToList();
            deleteTasks.AddRange(battlePassData.TasksDay);
            deleteTasks.Add(new BattlePassTasks
            {
                Index = missionData.Select
            });
            
            var randomTasks = RandomTasks(deleteTasks, MaxCountTasks);
            if (randomTasks.Count != MaxCountTasks) return;

            foreach (var index in randomTasks)
            {
                var battlePassTasks = new BattlePassTasks
                {
                    Index = index,
                    Count = 0,
                };
                tasks.Add(battlePassTasks);
            }

            battlePassData.TasksDay = tasks;
            
            UpdateMission(player);
        }
        
        public static void UpdateWeek(ExtPlayer player)
        {
            var missionData = player.GetMissionData();
            if (missionData == null)
                return;

            var battlePassData = player.BattlePassData;
            if (IsMaxLvl (battlePassData.Lvl))
                return;
            
            var tasks = new List<BattlePassTasks>();            
            var deleteTasks = battlePassData.TasksDay.ToList();
            deleteTasks.AddRange(battlePassData.TasksWeek);
            deleteTasks.Add(new BattlePassTasks
            {
                Index = missionData.Select
            });
            
            var randomTasks = RandomTasks(deleteTasks, MaxCountTasks);
            if (randomTasks.Count != MaxCountTasks) return;

            foreach (var index in randomTasks)
            {
                var battlePassTasks = new BattlePassTasks
                {
                    Index = index,
                    Count = 0,
                };
                tasks.Add(battlePassTasks);
            }

            battlePassData.TasksWeek = tasks;
        }

        public static void UpdateMission(ExtPlayer player)
        {
            TryUpdateMission(player);
        }

        private static bool TryUpdateMission(ExtPlayer player, bool paid = false)
        {
            if (player == null || !player.Exists) return false;
            var sessionData = player.GetSessionData();
            var accountData = player.GetAccountData();
            var characterData = player.GetCharacterData();
            var missionData = player.GetMissionData();
            var battlePassData = player.BattlePassData;
            if (sessionData == null || accountData == null || characterData == null ||
                missionData == null || battlePassData == null || characterData.UUID <= 0)
                return false;

            // Initial graph creation during character load happens before spawn;
            // only the paid route needs spawned, writable gameplay state.
            bool Current() => player.Exists && sessionData.IsConnect &&
                ReferenceEquals(player.GetSessionData(), sessionData) &&
                ReferenceEquals(player.GetAccountData(), accountData) &&
                ReferenceEquals(player.GetCharacterData(), characterData) &&
                ReferenceEquals(player.GetMissionData(), missionData) &&
                ReferenceEquals(player.BattlePassData, battlePassData) &&
                ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID), player) &&
                (!paid || (sessionData.LoggedIn && characterData.IsSpawned && sessionData.BalanceWritesOpen));

            lock (Character.Change.Repository.Gate)
            {
                if (!Current() || !MissionSelection.CanRefresh(missionData, 20, paid) ||
                    battlePassData.TasksDay == null || battlePassData.TasksWeek == null ||
                    battlePassData.TasksDay.Any(x => x == null) || battlePassData.TasksWeek.Any(x => x == null))
                    return false;

                var deleteTasks = battlePassData.TasksDay.ToList();
                deleteTasks.AddRange(battlePassData.TasksWeek);
                foreach (var item in missionData.Tasks)
                    deleteTasks.Add(new BattlePassTasks { Index = item.Index });

                var randomTasks = RandomTasks(deleteTasks, 20, MissionSlotIdToDiff);
                Func<bool> tryDebit = null;
                if (paid)
                    tryDebit = () => Current() && sessionData.BalanceWritesOpen && UpdateData.RedBucks(player, -500, msg:"BPOnSkip");

                if (!MissionSelection.CanRefresh(missionData, 20, paid)) return false;
                if (!Current() || !MissionSelection.TryReplace(missionData, randomTasks, 20, tryDebit))
                    return false;

                sessionData.IsInitMission = false;
                return true;
            }
        }
        //
        
        internal static bool ReconcileRetiredBlackMarketMission(BattlePassData bp, MissionData mission)
            => RetiredBlackMarketMission.ReplaceIncomplete(bp, mission, BattlePassTask);

        public static void UpdateReward(ExtPlayer player, int id, bool isEnd = false)
        {
            if (RetiredBlackMarketMission.IsRetired(id)) return;
            if (!player.IsCharacterData()) 
                return;

            var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == id);
            if (battlePassTask == null)
                return;
            
            var battlePass = player.BattlePassData.TasksDay
                .FirstOrDefault(t => t.Index == id && !t.IsDone);

            if (battlePass != null)
            {
                battlePass.Count++;
                
                if (battlePass.Count >= battlePassTask.Count)
                {
                    battlePass.IsDone = true;
                    AddExp(player, battlePassTask.Exp);
                    
                    Trigger.ClientEvent(player, "client.battlepass.missionComplite", battlePassTask.Text, LangFunc.GetText(LangType.Ru, DataName.BPEverydayComplete));
                }
            }

            battlePass = player.BattlePassData.TasksWeek
                .FirstOrDefault(t => t.Index == id && !t.IsDone);

            if (battlePass != null)
            {
                battlePass.Count++;
                
                if (battlePass.Count >= battlePassTask.Count)
                {
                    battlePass.IsDone = true;
                    AddExp(player, battlePassTask.Exp);
                    
                    Trigger.ClientEvent(player, "client.battlepass.missionComplite", battlePassTask.Text, LangFunc.GetText(LangType.Ru, DataName.BPEverydayComplete));
                }
            }
            
            //Миссии

            var missionData = player.GetMissionData();

            if (missionData.Select == id)
            {
                var mission = missionData.Tasks
                    .FirstOrDefault(t => t.Index == id);

                if (mission != null && !mission.IsDone)
                {
                    mission.Count++;

                    if (isEnd)
                        mission.Count = battlePassTask.Count;
                    
                    if (mission.Count >= battlePassTask.Count)
                    {
                        mission.IsDone = true;
                        
                        Trigger.ClientEvent(player, "client.battlepass.missionComplite", battlePassTask.Text, LangFunc.GetText(LangType.Ru, DataName.MissionComplete));
                    }
                }
            }
        }

        public static string GetSerial()
        {
            try
            {
                var rand = new Random();
                int serial = rand.Next(100_000, 999_999);
                return $"BT{(int)SeasonId}{serial}";
            }
            catch (Exception e)
            {
                Log.Write($"GetSerial Exception: {e.ToString()}");
                return $"BT{(int)SeasonId}000000";
            }
        }

        private static NeptuneEvo.Database.BattlePassClaim ClaimOne(ExtPlayer player, int index, bool premium, bool isMessage)
        {
            var character = player.GetCharacterData();
            var session = player.GetSessionData();
            var progress = player.BattlePassData;
            if(character==null||session==null||progress==null||SeasonId==SeasonId.Close||
                !session.BalanceWritesOpen||index<0||index>=progress.Lvl||premium&&!progress.IsPremium)return null;
            var matches=(premium?BattlePassAwardsPremium:BattlePassAwards)
                .Where(x=>x.Id==index&&NeptuneEvo.Database.BattlePassClaimStore.MatchesGender(x.Gender,character.Gender)).Take(2).ToList();
            if(matches.Count!=1||matches[0].Type==BattlePassRewardType.None)return null;
            var award=matches[0];
            Func<int,string> itemData=null;
            if(award.Type==BattlePassRewardType.Item)
            {
                var itemId=(ItemId)award.ItemId;
                if(!Chars.Repository.ItemsInfo.ContainsKey(itemId))return null;
                itemData=_=>CustomDamage.WeaponsHP.TryGetValue(itemId,out int hp)?$"{GetSerial()}_{hp}":
                    itemId==ItemId.BodyArmor?"100":award.Data??"";
            }
            var result=NeptuneEvo.Database.Models.Money.ClaimBattlePassReward(player,SeasonId,award,premium,itemData);
            if(result?.Applied!=true||!result.CachePublished||!ReferenceEquals(player.GetSessionData(),session)||
                !ReferenceEquals(player.GetCharacterData(),character)||!ReferenceEquals(player.BattlePassData,progress))return result;
            try
            {
                switch(award.Type)
                {
                    case BattlePassRewardType.Item:
                        Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.Warehouse,
                            LangFunc.GetText(LangType.Ru,DataName.Posilka,Chars.Repository.ItemsInfo[(ItemId)award.ItemId].Name),DateTime.Now);
                        if(isMessage)Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            LangFunc.GetText(LangType.Ru,DataName.YouGetItemSklad,Chars.Repository.ItemsInfo[(ItemId)award.ItemId].Name),6000);
                        break;
                    case BattlePassRewardType.Vip:
                        if(isMessage)Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            LangFunc.GetText(LangType.Ru,DataName.YouGetVipDays,Group.GroupNames[award.ItemId],award.Count),6000);
                        break;
                    case BattlePassRewardType.Money:
                        GameLog.Money("system",$"player({character.UUID})",award.Count,"BPGiveBonus");
                        if(isMessage)Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            LangFunc.GetText(LangType.Ru,DataName.YouWonMoneyAmount,Wallet.Format(award.Count)),6000);
                        break;
                    case BattlePassRewardType.Donate:
                        if(isMessage)Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                            LangFunc.GetText(LangType.Ru,DataName.YouWinRb,award.Count),5000);
                        break;
                }
            }
            catch(Exception e){Log.Write($"Battle Pass reward presentation failed: {e.GetType().Name}");}
            return result;
        }

        private static void PublishClaims(ExtPlayer player,BattlePassData data)
        {
            if(data==null||!ReferenceEquals(player.BattlePassData,data))return;
            Trigger.ClientEvent(player,"client.battlepass.takeSuccess",
                JsonConvert.SerializeObject(data.TookReward),JsonConvert.SerializeObject(data.TookRewardPremium));
        }

        [RemoteEvent("server.battlepass.take")]
        public void Take(ExtPlayer player, int index, bool isPrem)
        {
            var data=player.BattlePassData;
            var session=player.GetSessionData();
            var character=player.GetCharacterData();
            if(data==null||session==null||character==null)return;
            var result=ClaimOne(player,index,isPrem,true);
            if(!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character))return;
            if(result?.Applied==true)
            {
                PublishClaims(player,data);
                if(!result.CachePublished)Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,
                    "Награда сохранена. Переподключитесь для синхронизации.",5000);
                return;
            }
            if(result?.Already==true)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.AlreadyTakeAward),3000);
                PublishClaims(player,data);return;
            }
            Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось получить награду. Попробуйте позже.",5000);
        }

        [RemoteEvent("server.battlepass.takeAll")]
        public void TakeAll(ExtPlayer player)
        {
            var character=player.GetCharacterData();
            var session=player.GetSessionData();
            var data=player.BattlePassData;
            if(character==null||session==null||data==null||data.TookReward==null||data.TookRewardPremium==null||!session.BalanceWritesOpen)return;
            var candidates=BattlePassAwards.Where(x=>x.Id>=0&&x.Id<data.Lvl&&x.Type!=BattlePassRewardType.None&&
                    NeptuneEvo.Database.BattlePassClaimStore.MatchesGender(x.Gender,character.Gender)&&!data.TookReward.Contains(x.Id))
                .Select(x=>(id:x.Id,premium:false)).Distinct().ToList();
            if(data.IsPremium)candidates.AddRange(BattlePassAwardsPremium.Where(x=>x.Id>=0&&x.Id<data.Lvl&&x.Type!=BattlePassRewardType.None&&
                    NeptuneEvo.Database.BattlePassClaimStore.MatchesGender(x.Gender,character.Gender)&&!data.TookRewardPremium.Contains(x.Id))
                .Select(x=>(id:x.Id,premium:true)).Distinct());
            int applied=0,failed=0;
            foreach(var candidate in candidates)
            {
                if(!session.BalanceWritesOpen||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character)||
                    !ReferenceEquals(player.BattlePassData,data)){failed++;break;}
                var result=ClaimOne(player,candidate.id,candidate.premium,false);
                if(result?.Applied==true)applied++;
                else if(result?.Already!=true)failed++;
                if(result?.Unknown==true||result?.CachePublished==false){if(result?.Applied==true)failed++;break;}
            }
            if(!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetCharacterData(),character))return;
            PublishClaims(player,data);
            if(failed>0||applied<candidates.Count&& !session.BalanceWritesOpen)
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,$"Получено наград: {applied}. Остальные попробуйте получить позже.",5000);
            else if(applied>0)
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouTakeAllAwards),3000);
            else
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoActiveAwards),7000);
        }

        //[RemoteEvent("server.battlepass.buyPremium")]
        public static void BuyPremium(ExtPlayer player, bool isBuyDonate = false)
        {
            
            var accountData = player.GetAccountData();
            if (accountData == null || (!isBuyDonate &&
                (!player.IsCharacterData() || player.GetSessionData()?.BalanceWritesOpen != true)))
                return;
            
            var battlePassData = player.BattlePassData;
            if (battlePassData == null) return;
            if (battlePassData.IsPremium)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyHaveBp), 3000);
                return;
            }
            if (DonatePack.IsDonate(player))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PaymetnLoad), 5000);
                return;
            }
            
            if (!isBuyDonate && accountData.RedBucks < PricePremium)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }
            
            // isBuyDonate is reached only from the existing server-confirmed
            // DonatePack payment path, not a client-supplied argument.
            if (!BattlePassPurchase.TryUnlockPremium(battlePassData,
                () => isBuyDonate || UpdateData.RedBucks(player, -PricePremium, msg:"BPBuyPremium")))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter,
                    LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }
            
            //Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouBuyBp), 3000);
            Players.Phone.Messages.Repository.AddSystemMessage(player, (int)DefaultNumber.RegalRP, LangFunc.GetText(LangType.Ru, DataName.YouBuyBp), DateTime.Now);

            Trigger.ClientEvent(player, "client.battlepass.buyPremiumSuccess");
        }
        
        //
        
        private static int MaxExp = 50;
        private static int MissionExpDivide = 5;
        
        public static void AddExp(ExtPlayer player, int exp)
        {
            if (player == null)
                return;
            
            var battlePassData = player.BattlePassData;

            battlePassData.Exp += exp;

            if (battlePassData.Exp >= MaxExp)
            {
                battlePassData.Exp = battlePassData.Exp - MaxExp;
                AddLvl(player);
            }
        }
        
        //

        private static int MaxLvl = BattlePassAwards
                                    .GroupBy(bp => bp.Id)
                                    .ToList().Count;

        public static bool IsMaxLvl(int lvl) => lvl >= MaxLvl;

        public static void AddLvl(ExtPlayer player, int lvl = 1)
        {
            var accountData = player.GetAccountData();
            if (accountData == null)
                return;
            
            var battlePassData = player.BattlePassData;

            battlePassData.Lvl += lvl;

            GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, $"BattlePassLvlUp({battlePassData.Lvl})");
            
            if (IsMaxLvl (battlePassData.Lvl))
            {
                battlePassData.Lvl = MaxLvl;
                battlePassData.Exp = 0;
                battlePassData.TasksDay.Clear();
                battlePassData.TasksWeek.Clear();
            }
        }
        
        //
        
        private static int MaxTime = 60 * 3; //Бонус каждые 3 часы
        private static int TimeExp = 2; //Дает при кажом 3 - м часе

        public static void UpdateTime(ExtPlayer player)
        {
            if (player == null)
                return;
            
            var battlePassData = player.BattlePassData;
            if (battlePassData == null)
                return;
            
            battlePassData.Time++;

            if (battlePassData.Time >= MaxTime)
            {
                battlePassData.Time = 0;
                AddExp(player, TimeExp);
            }

        }

        //

        private static List<BattlePassBuyLvl> BattlePassBuyLvls = new List<BattlePassBuyLvl>
        {
            new BattlePassBuyLvl(1600, 1),
            new BattlePassBuyLvl(6666, 5),
            new BattlePassBuyLvl(29999, 25),
        };


        [RemoteEvent("server.battlepass.buyLvl")]
        public void BuyLvl(ExtPlayer player, int index)
        {
            
            var accountData = player.GetAccountData();
            if (accountData == null || !player.IsCharacterData() || player.GetSessionData()?.BalanceWritesOpen != true)
                return;

            if (!BattlePassPurchase.TryGetOffer(BattlePassBuyLvls, index, out var buyLvl))
                return;
            if (DonatePack.IsDonate(player))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.PaymetnLoad), 5000);
                return;
            }
            
            if (accountData.RedBucks < buyLvl.PriceRB)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }
            var battlePassData = player.BattlePassData;
            if (battlePassData == null) return;
            if (IsMaxLvl (battlePassData.Lvl))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyMaxLvl), 3000);
                return;
            }

            if (!BattlePassPurchase.TryBuyLevels(battlePassData, buyLvl, MaxLvl,
                price => UpdateData.RedBucks(player, -price, msg:$"BPBuyLvl({buyLvl.Lvl})"), out var granted))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }

            GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, $"BattlePassLvlUp({battlePassData.Lvl})");
            Players.Phone.Messages.Repository.AddSystemMessage(player, (int)DefaultNumber.RegalRP, LangFunc.GetText(LangType.Ru, DataName.BpBuyLvl, granted, buyLvl.PriceRB), DateTime.Now);
            
            Trigger.ClientEvent(player, "client.battlepass.updateLvlAndExp", battlePassData.Lvl, battlePassData.Exp, IsMaxLvl (battlePassData.Lvl));
        }
        
        
        //Миссии
        public static bool isStatusActive(List<MissionTasks> tasks, int index)
        {
            return tasks[index].IsReward;
        }
        
        public static bool isActiveBox (ExtPlayer player, int id)
        {
            var missionData = player.GetMissionData();

            if (missionData == null)
                return false;

            var index = missionData.Tasks
                .FindIndex(mt => mt.Index == id);

            if (index == -1)
                return false;
            
            if (index == 0)
                return true;
            
            if ((index == 1 || index == 2) && isStatusActive (missionData.Tasks, 0))
                return true;

            if ((index == 3) && isStatusActive (missionData.Tasks, 1))
                return true;

            if ((index == 4) && isStatusActive (missionData.Tasks, 3))
                return true;

            if ((index == 5) && isStatusActive (missionData.Tasks, 4))
                return true;

            //

            if ((index == 6) && isStatusActive (missionData.Tasks, 2))
                return true;

            if ((index == 7 || index == 10) && isStatusActive (missionData.Tasks, 6))
                return true;

            if ((index == 8) && isStatusActive (missionData.Tasks, 7))
                return true;

            if ((index == 9) && isStatusActive (missionData.Tasks, 8))
                return true;

            if ((index == 11) && isStatusActive (missionData.Tasks, 10))
                return true;

            if ((index == 12 || index == 13) && isStatusActive (missionData.Tasks, 11))
                return true;

            if ((index == 14) && isStatusActive (missionData.Tasks, 12))
                return true;

            if ((index == 15) && isStatusActive (missionData.Tasks, 13))
                return true;

            if ((index == 16) && isStatusActive (missionData.Tasks, 15))
                return true;

            if ((index == 17) && isStatusActive (missionData.Tasks, 16))
                return true;

            if ((index == 18) && isStatusActive (missionData.Tasks, 17))
                return true;

            if ((index == 19) && isStatusActive(missionData.Tasks, 18))
                return true;

            if ((index == 20) && isStatusActive (missionData.Tasks, 19))
                return true;

            return false;
        }


        private static readonly int OneMissionExp = 2;
        private static readonly int AllMissionExp = 10;
        private static readonly int AllMissionMoney = 2000;
        
        [RemoteEvent("server.battlepass.setMissions")]
        public static void SetMissions(ExtPlayer player, int id)
        {
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return;

            var missionData = player.GetMissionData();
            if (missionData == null)
                return;

            if (!isActiveBox (player, id))
            {
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.DontCompletePrevios), 3000);
                return;
            }

            if (missionData.Tasks.Any(t => t.Index == id && t.IsReward))
            {
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.QuestCompletedAward), 3000);
                return;
            }

            var battlePassTask = BattlePassTask.FirstOrDefault(b => b.Id == id);
            if (battlePassTask == null)
                return;
            
            if (missionData.Select != id)
            {
                missionData.Select = id;
                Trigger.ClientEvent(player, "client.battlepass.updateMissions", missionData.Select, JsonConvert.SerializeObject(missionData.Tasks));
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouTakeMissonBp, battlePassTask.Text), 3000);
            }
            else
            {
                var task = missionData.Tasks
                    .FirstOrDefault(t => t.Index == id);
                
                if (task != null && task.IsDone && !task.IsReward)
                {
                    task.IsReward = true;
                    missionData.Select = -1;

                    var count = missionData.Tasks.Where(t => t.IsReward).Count();
                    
                    if (count == 20)
                    {
                        AddExp(player, AllMissionExp);
                        Wallet.Change(player, AllMissionMoney);
                        GameLog.Money($"player({characterData.UUID})", $"system", AllMissionMoney, $"BPsetMissionsAll"); 
                        Trigger.SendChatMessage(player,LangFunc.GetText(LangType.Ru, DataName.YouGetBonusBp));
                    }
                    
                    Trigger.ClientEvent(player, "client.battlepass.updateMissions", missionData.Select, JsonConvert.SerializeObject(missionData.Tasks));
                    //
                    AddExp(player, OneMissionExp);
                    MoneySystem.Wallet.Change(player, battlePassTask.MissionMoney);
                    GameLog.Money($"player({characterData.UUID})", $"system", battlePassTask.MissionMoney, $"BPsetMissions");         
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.BpTake), 3000);
                    return;
                }
                Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouDontCompleteQuest), 3000);
            }

        }
        
        [RemoteEvent("server.battlepass.skip")]
        public static void OnSkip(ExtPlayer player)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var accountData = player.GetAccountData();
                if (accountData == null)
                    return;
                
                var missionData = player.GetMissionData();
                if (missionData == null)
                    return;

                if (missionData.Select != -1)
                {
                    if (RetiredBlackMarketMission.IsRetired(missionData.Select)) return;
                    if (accountData.RedBucks < 150)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                        return;
                    }
            
                    UpdateData.RedBucks(player, -150, msg:"BPOnSkip");
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.YouCompleteQuest), 3000);
                    
                    UpdateReward(player, missionData.Select, isEnd: true);
                    SetMissions(player, missionData.Select);
                }
                else
                {
                    var count = missionData.Tasks.Where(t => t.IsReward).Count();
                    
                    if (count < 20)
                    {
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.CantRefreshMissons), 3000);
                        return;
                    }
                    if (accountData.RedBucks < 500)
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                        return;
                    }
            
                    if (!TryUpdateMission(player, paid: true))
                    {
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter,
                            "Не удалось обновить сеть заданий. Средства не списаны.", 5000);
                        return;
                    }
                    Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.RefreshMissions), 3000);

                    var missionsTask = GetMissionTasks(missionData.Tasks);
                
                    sessionData.IsInitMission = true;

                    Trigger.ClientEvent(player, "client.battlepass.updateMissions", missionData.Select, JsonConvert.SerializeObject(missionData.Tasks), missionsTask);
                }
            }
            catch (Exception e)
            {
                Log.Write($"CMD_t1 Exception: {e.ToString()}");
            }
        }
        
        
        

    }
}