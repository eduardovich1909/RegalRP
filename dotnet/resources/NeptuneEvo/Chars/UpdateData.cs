using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Accounts;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Character;
using NeptuneEvo.Fractions;
using Redage.SDK;
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Localization;
using NeptuneEvo.Core;
using NeptuneEvo.Quests;

namespace NeptuneEvo.Chars
{
    class UpdateData : Script
    {
        /// <summary>
        /// Логгер
        /// </summary>
        private static readonly nLog Log = new nLog("Chars.UpdateData");
        public static bool RedBucks(ExtPlayer player, int value, string msg)
        {
            var accountData = player.GetAccountData();
            if (accountData == null) return false;
            int updated;
            lock (accountData)
            {
                if (player.GetSessionData()?.BalanceWritesOpen != true ||
                    (value < 0 && Admin.IsServerStoping) ||
                    !MoneySystem.BalanceRules.TryChange(accountData.RedBucks, value, out var next)) return false;
                updated = accountData.RedBucks = (int)next;
                Database.Models.Money.AddDonateUpdate(accountData.Login, updated);
            }
            try
            {
                Trigger.ClientEvent(player, "client.accountStore.Redbucks", updated);
                if (!string.IsNullOrEmpty(msg))
                    GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, $"{msg} ({value} RedBucks)");
            }
            catch (Exception e) { Log.Write($"RedBucks notification failed: {e.GetType().Name}"); }
            return true;
        }
        public static byte CanIChange(ExtPlayer player, int value, bool errortext = false)
        {
            try
            {
                var characterData = player.GetCharacterData();
                if (characterData == null) return 0;

                //if (Main.ServerNumber != 0 && (characterData.AdminLVL >= 1 && characterData.AdminLVL <= 6))
                //{
                //    if(errortext) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Подобные денежные операции недоступны для администрации.", 3000);
                //    return 1;
                //}
                if (Core.Admin.IsServerStoping)
                {
                    if (errortext) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ServRestarting), 3000);
                    return 2;
                }
                if (0 > value)
                    return 3;
                
                if (characterData.Money < value)
                {
                    if (errortext) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoMoneyForIt, MoneySystem.Wallet.Format(value - characterData.Money)), 5000);
                    return 3;
                }

                return 255; // Everything is good
            }
            catch (Exception e)
            {
                Log.Write($"Money Exception: {e.ToString()}");
                return 0;
            }
        }
        public static void Work(ExtPlayer player, int value)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return;
                
                if (characterData.WorkID == value) 
                    return;
                
                characterData.WorkID = value;
                
                if (sessionData.WorkData != null)
                    sessionData.WorkData.PointsCount = 0;
                
                Trigger.ClientEvent(player, "client.charStore.WorkID", value);
            }
            catch (Exception e)
            {
                Log.Write($"WorkId Exception: {e.ToString()}");
            }
        }
        // A single level transition implementation serves ordinary, admin and
        // durable case/package progression, including jumps over thresholds.
        internal static void PublishLevelTransition(ExtPlayer player, int previousLevel, int level)
        {
            if (previousLevel == level) return;
            if ((previousLevel == 0) != (level == 0))
                Trigger.DamageDisable(player, level == 0);
            if ((previousLevel <= 5) != (level <= 5))
                player.SetSharedData("NewUser", level <= 5);
            if ((previousLevel >= 100 && previousLevel <= 149) != (level >= 100 && level <= 149))
                player.SetSharedData("Old1", level >= 100 && level <= 149);
            if ((previousLevel >= 150 && previousLevel <= 199) != (level >= 150 && level <= 199))
                player.SetSharedData("Old3", level >= 150 && level <= 199);
            if ((previousLevel >= 200) != (level >= 200))
                player.SetSharedData("Old2", level >= 200);
        }

        public static bool Level(ExtPlayer player, int value)
            => ApplyProgress(player, value, 0, true, true);

        public static bool AdminExperience(ExtPlayer player, int value)
            => ApplyProgress(player, value, 0, false, true);

        // XP grants from existing quests, bonuses and PayDay remain explicit.
        public static void Exp(ExtPlayer player, int value, int salary = 0)
            => ApplyProgress(player, value, salary, false, false);

        private static bool ApplyProgress(ExtPlayer player, int value, int salary, bool levelAdjustment, bool administrative)
        {
            try
            {
                if (player == null) return false;
                var accountData = player.GetAccountData();
                var characterData = player.GetCharacterData();
                var sessionData = player.GetSessionData();
                if (accountData == null || characterData == null || sessionData == null) return false;
                lock (characterData)
                {
                    if (characterData.PurchaseProgressUncertain || !sessionData.IsConnect ||
                        !ReferenceEquals(player.GetCharacterData(), characterData) ||
                        !ReferenceEquals(player.GetAccountData(), accountData) ||
                        !ReferenceEquals(player.GetSessionData(), sessionData)) return false;
                    int previousLevel = characterData.LVL;
                    var progress = levelAdjustment
                        ? ProgressionRules.AdjustLevel(previousLevel, characterData.EXP, value)
                        : administrative
                            ? ProgressionRules.AdjustExperience(previousLevel, characterData.EXP, value)
                            : ProgressionRules.Grant(previousLevel, characterData.EXP, value);
                    // The calculation finishes before either field is published.
                    characterData.LVL = progress.level;
                    characterData.EXP = progress.exp;
                    PublishProgress(player, accountData, previousLevel, progress.level, progress.exp, salary, administrative);
                    return true;
                }
            }
            catch (Exception e) { Log.Write($"Progress change rejected: {e.GetType().Name}"); return false; }
        }

        // Reward transactions have already committed the exact XP snapshot.
        // Reacquire only the character lock for notification, so a newer grant
        // or a replaced session is never overwritten by a stale purchase UI.
        internal static void PublishDurableProgress(ExtPlayer player, AccountData account, CharacterData character,
            SessionData session, int previousLevel)
        {
            lock (character)
            {
                if (!session.IsConnect || !ReferenceEquals(player.GetSessionData(), session) ||
                    !ReferenceEquals(player.GetAccountData(), account) || !ReferenceEquals(player.GetCharacterData(), character)) return;
                PublishProgress(player, account, previousLevel, character.LVL, character.EXP, 0, false);
            }
        }

        internal static void PublishPassiveProgress(PassivePlaytimeState state, int previousLevel, bool gained)
        {
            var character=state.Character;
            lock(character)
            {
                if (!PassiveProgressRuntime.ExactActor(state) || !state.Session.IsConnect) return;
                var player=state.Player;
                if (gained)
                {
                    try
                    {
                        PublishLevelTransition(player,previousLevel,character.LVL);
                        if(character.LVL>previousLevel)
                        {
                            Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,
                                LangFunc.GetText(LangType.Ru,DataName.NewLvl,character.LVL),15000);
                            Utils.Analytics.HelperThread.AddEvent("levelup",state.Account.Email,state.Account.Ga,character.LVL);
                        }
                    }
                    catch(Exception e){Log.Write($"Passive level notification failed: {e.GetType().Name}");}
                }
                try
                {
                    Trigger.ClientEvent(player,"client.progression.passive",character.EXP,character.LVL,
                        character.PassiveXpMilliseconds,gained);
                }
                catch(Exception e){Log.Write($"Passive progress notification failed: {e.GetType().Name}");}
            }
        }

        private static void PublishProgress(ExtPlayer player, AccountData account, int previousLevel,
            int level, int exp, int salary, bool administrative)
        {
            try
            {
                PublishLevelTransition(player, previousLevel, level);
                if (!administrative && level > previousLevel)
                {
                    Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter,
                        LangFunc.GetText(LangType.Ru, DataName.NewLvl, level), 15000);
                    Utils.Analytics.HelperThread.AddEvent("levelup", account.Email, account.Ga, level);
                }
            }
            catch (Exception e) { Log.Write($"Level transition notification failed: {e.GetType().Name}"); }
            try
            {
                if (administrative)
                {
                    Trigger.ClientEvent(player, "client.charStore.EXP", exp);
                    Trigger.ClientEvent(player, "client.charStore.LVL", level);
                }
                else
                {
                    // Preserve the existing salary/XP UI contract. Passive XP timing is separate.
                    Trigger.ClientEvent(player, "payday", exp, level, salary);
                }
            }
            catch (Exception e) { Log.Write($"Progress notification failed: {e.GetType().Name}"); }
        }

        public static uint GetPlayerDimension(ExtPlayer player)
        {
            try
            {
                if (player == null) return 0;
                if (Thread.CurrentThread.Name != "Main")
                {
                    SessionData sessionData = player.GetSessionData();
                    if (sessionData != null) return sessionData.Dimension;
                }
                return player.Dimension;
            }
            catch (Exception e)
            {
                Main.Log.Write($"GetPlayerDimension Exception: {e.ToString()}");                
            }
            return 0;
        }
        // НЕТ БЕЗОПАСНОСТИ ПОТОКОВ, При неправильном использовании сервер может падать
        public static uint GetVehicleDimension(ExtVehicle vehicle)
        {
            try
            {
                if (Thread.CurrentThread.Name != "Main") return 0;
                if (vehicle == null) return 0;
                return vehicle.Dimension;
            }
            catch (Exception e)
            {
                Main.Log.Write($"GetVehicleDimension Exception: {e.ToString()}");
            }
            return 0;
        }
    }
}
