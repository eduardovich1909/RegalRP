using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using LinqToDB;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Quests;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NeptuneEvo.Character.Save
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Core.Character.Save");
        public static async Task SaveSql(ServerBD db, ExtPlayer player)
        {
            double saveStart = ServerPerformance.Stamp();
            bool saveError = false;
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return;
                var capturedSession = player.GetSessionData();
                void FreezeLicenseWrites()
                {
                    characterData.LicenseStateUncertain = true;
                    // Async logout save belongs to the captured actor; never freeze a
                    // different character/login attached to this entity after reconnect.
                    if (capturedSession != null && ReferenceEquals(player.GetCharacterData(), characterData) &&
                        ReferenceEquals(player.GetSessionData(), capturedSession))
                        capturedSession.BalanceWritesOpen = false;
                }

                bool dailyOnlineSaved = NeptuneEvo.Character.DailyOnlineRewardRuntime.FlushClosed(capturedSession?.PassivePlaytime);
                bool passiveSaved = NeptuneEvo.Character.PassiveProgressRuntime.FlushClosed(player, characterData, capturedSession);
                bool survivalSaved = NeptuneEvo.Character.SurvivalRuntime.FlushClosed(player, characterData, capturedSession);
                if (!dailyOnlineSaved || !passiveSaved || !survivalSaved)
                    throw new InvalidOperationException("Final daily online reward, passive XP or survival checkpoint is still pending.");

                void FreezeProgressWrites()
                {
                    characterData.PurchaseProgressUncertain = true;
                    if (capturedSession != null && ReferenceEquals(player.GetCharacterData(), characterData) &&
                        ReferenceEquals(player.GetSessionData(), capturedSession))
                        capturedSession.BalanceWritesOpen = false;
                }

                var missionData = player.GetMissionData();

                Bank.SetSave(characterData.Bank);
                
                await Customization.SaveCharacter(db, player, characterData.UUID);

                await qMain.Save(db, player, characterData.UUID);

                await BindConfig.Repository.Save(db, player, characterData.UUID);

                await Config.Repository.Save(db, player, characterData.UUID);
                
                await BattlePass.Repository.Save(db, player, characterData.UUID);

                await Players.Phone.Repository.SaveSettings(db, player, characterData.UUID);
                

                bool balanceSaved = await NeptuneEvo.Database.Models.Money.FlushWallet(db, characterData.UUID);
                int saved = await db.Characters
                    .Where(v => v.Uuid == characterData.UUID)
                    .Set(v => v.Pos, JsonConvert.SerializeObject(characterData.CurPosition))
                    .Set(v => v.Armor, characterData.Armor)
                    .Set(v => v.Bank, characterData.Bank)
                    .Set(v => v.Work, characterData.WorkID)
                    .Set(v => v.Drugaddi, characterData.DrugsAddiction)
                    .Set(v => v.Arrest, characterData.ArrestTime)
                    .Set(v => v.Wanted, JsonConvert.SerializeObject(characterData.WantedLVL))
                    .Set(v => v.Unwarn, characterData.Unwarn)
                    .Set(v => v.Unmute, characterData.Unmute)
                    .Set(v => v.Hotel, characterData.HotelID)
                    .Set(v => v.Hotelleft, characterData.HotelLeft)
                    .Set(v => v.Onduty, characterData.OnDutyName)
                    .Set(v => v.Lasthour, characterData.LastHourMin)
                    .Set(v => v.Demorgan, characterData.DemorganTime)
                    .Set(v => v.Contacts, JsonConvert.SerializeObject(characterData.Contacts))
                    .Set(v => v.Achiev, JsonConvert.SerializeObject(characterData.Achievements))
                    // PetName is exclusively updated by the durable pet-shop transaction.
                    .Set(v => v.Demorganinfo, JsonConvert.SerializeObject(characterData.DemorganInfo))
                    .Set(v => v.Warninfo, JsonConvert.SerializeObject(characterData.WarnInfo))
                    .Set(v => v.Time, JsonConvert.SerializeObject(characterData.Time))
                    .Set(v => v.Deaths, characterData.Deaths)
                    .Set(v => v.Kills, characterData.Kills)
                    .Set(v => v.Eattimes, characterData.EatTimes)
                    .Set(v => v.Revived, characterData.Revived)
                    .Set(v => v.Handshaked, characterData.Handshaked)
                    .Set(v => v.Jobskills, JsonConvert.SerializeObject(characterData.JobSkills))
                    .Set(v => v.Refcode, characterData.RefCode)
                    .Set(v => v.IsBannedMP, characterData.IsBannedMP)
                    .Set(v => v.BanMPReason, characterData.BanMPReason)
                    .Set(v => v.IsBannedCrime, characterData.IsBannedCrime)
                    .Set(v => v.BanCrimeReason, characterData.BanCrimeReason)
                    .Set(v => v.MissionTask, JsonConvert.SerializeObject(missionData))
                    .Set(v => v.SelectedQuest, characterData.SelectedQuest)
                    .Set(v => v.IsForbesShow, characterData.IsForbesShow)
                    .Set(v => v.FractionTasksData, JsonConvert.SerializeObject(player.FractionTasksData))
                    .Set(v => v.IsLucky, characterData.IsLucky)
                    .UpdateAsync();
                // Ownership writes coordinate with the auction's live character lock;
                // never include a stale Biz snapshot in the earlier asynchronous save.
                lock(NeptuneEvo.Character.Change.Repository.Gate)
                lock(characterData)
                {
                    bool persistProgress=!characterData.PurchaseProgressUncertain;
                    if (persistProgress && (!characterData.PersistedProgressLevel.HasValue || !characterData.PersistedProgressExp.HasValue))
                    {
                        FreezeProgressWrites();
                        persistProgress=false;
                    }
                    var rows=db.Characters.Where(v=>v.Uuid==characterData.UUID);
                    if (persistProgress)
                        rows=rows.Where(v=>v.Lvl==characterData.PersistedProgressLevel.Value&&v.Exp==characterData.PersistedProgressExp.Value);
                    var current=rows.Set(v=>v.Uuid,v=>v.Uuid);
                    // Survival damage commits HP under this same lock. Do not write an older async snapshot.
                    if(!characterData.SurvivalStateUncertain&&
                        ReferenceEquals(player.GetCharacterData(),characterData)&&ReferenceEquals(player.GetSessionData(),capturedSession))
                    {
                        // Different runtime objects after reconnect do not share this lock.
                        // A newer durable survival revision must retain its committed HP.
                        ulong healthRevision=characterData.Survival.Revision;
                        int savedHealth=characterData.Health;
                        current=current.Set(v=>v.Health,v=>v.SurvivalRevision==healthRevision?savedHealth:v.Health);
                    }
                    if(!Core.BusinessManager.IsReleaseOwnershipBlocked(characterData.UUID))current=current.Set(v=>v.Biz,JsonConvert.SerializeObject(characterData.BizIDs));
                    // Reciprocal wedding fields and surname references are
                    // committed by WeddingStore/RenameStore, never periodic snapshots.
                    if(!characterData.CreatorStateUncertain)current=current.Set(v=>v.Gender,Convert.ToSByte(characterData.Gender));
                    if(!characterData.PurchaseWarnUncertain)
                        current=current.Set(v=>v.Warns,characterData.Warns);
                    if(persistProgress)
                        current=current.Set(v=>v.Lvl,characterData.LVL).Set(v=>v.Exp,characterData.EXP)
                            .Set(v=>v.Earnedmoney,characterData.EarnedMoney);
                    if(!characterData.PurchaseProgressUncertain && !characterData.LicenseStateUncertain)
                    {
                        try
                        {
                            if (NeptuneEvo.Database.LicenseSnapshotStore.Save(db, characterData.UUID,
                                characterData.LicensePersistenceBaseline, characterData.Licenses, out var committed))
                            {
                                characterData.Licenses = committed;
                                characterData.LicensePersistenceBaseline = NeptuneEvo.Database.LicenseSnapshotRules.Normalize(committed);
                            }
                            else
                            {
                                FreezeLicenseWrites();
                            }
                        }
                        catch
                        {
                            // Commit acknowledgement may be lost; never overwrite the database with
                            // the pre-transaction license cache on later saves.
                            FreezeLicenseWrites();
                            throw;
                        }
                    }
                    try
                    {
                        if(current.Update()!=1)
                            throw new InvalidOperationException("Character snapshot save incomplete.");
                        if (persistProgress)
                        {
                            characterData.PersistedProgressLevel=characterData.LVL;
                            characterData.PersistedProgressExp=characterData.EXP;
                        }
                    }
                    catch
                    {
                        if (persistProgress) FreezeProgressWrites();
                        throw;
                    }
                }
                if (saved != 1 || !balanceSaved)
                    throw new InvalidOperationException("Character save incomplete.");
                
                if (Admin.IsServerStoping)
                    player.IsRestartSaveCharacterData = true;
            }
            catch (Exception e)
            {
                saveError = true;
                Log.Write($"SaveSql Exception: {e.ToString()}");
            }
            finally
            {
                ServerPerformance.Observe(ServerPerformance.CharacterSave, saveStart, saveError);
            }
        }
        
        public static void SaveBiz(ExtPlayer player)
        {
            var characterData=player.GetCharacterData();
            if(characterData==null)return;
            Trigger.SetTask(() =>
            {
                try
                {
                    using var db = new ServerBD("MainDB");//В отдельном потоке

                    lock(NeptuneEvo.Character.Change.Repository.Gate)
                    lock(characterData)
                    {
                        if(!ReferenceEquals(player.GetCharacterData(),characterData)||
                            !ReferenceEquals(Main.GetPlayerByUUID(characterData.UUID),player)||
                            Core.BusinessManager.IsReleaseOwnershipBlocked(characterData.UUID))return;
                        db.Characters
                        .Where(v => v.Uuid == characterData.UUID)
                        .Set(v => v.Biz, JsonConvert.SerializeObject(characterData.BizIDs))
                        .Update();
                    }
                }
                catch (Exception e)
                {
                    Debugs.Repository.Exception(e);
                }
            });
        }
        public static void SaveAdminLvl(int uuid, int lvl)
        {
            Trigger.SetTask(async () =>
            {
                try
                {
                    await using var db = new ServerBD("MainDB");//В отдельном потоке

                    await db.Characters
                        .Where(v => v.Uuid == uuid)
                        .Set(v => v.Adminlvl, lvl)
                        .UpdateAsync();
                }
                catch (Exception e)
                {
                    Debugs.Repository.Exception(e);
                }
            });
        }
        public static void SaveUnMute(int uuid, int minute)
        {
            Trigger.SetTask(async () =>
            {
                try
                {
                    await using var db = new ServerBD("MainDB");//В отдельном потоке

                    await db.Characters
                        .Where(v => v.Uuid == uuid)
                        .Set(v => v.Unmute, minute)
                        .UpdateAsync();
                }
                catch (Exception e)
                {
                    Debugs.Repository.Exception(e);
                }
            });
        }
        public static void AddMoney(int uuid, int money)
        {
            Trigger.SetTask(async () =>
            {
                try
                {
                    await using var db = new ServerBD("MainDB");//В отдельном потоке

                    var character = await db.Characters 
                        .Select(c => new {c.Uuid, c.Money}) 
                        .Where(c => c.Uuid == uuid) 
                        .FirstOrDefaultAsync();

                    if (character != null)
                    {
                        await db.Characters 
                            .Where(c => c.Uuid == character.Uuid) 
                            .Set(c => c.Money, character.Money + money) 
                            .UpdateAsync(); 
                    }
                }
                catch (Exception e)
                {
                    Debugs.Repository.Exception(e);
                }
            });
        }
        public static async Task ResetLuckyWheel()
        {
            await using var db = new ServerBD("MainDB");

            await db.Characters
                .Set(c => c.IsLucky, false)
                .UpdateAsync();
        }
    }
}
