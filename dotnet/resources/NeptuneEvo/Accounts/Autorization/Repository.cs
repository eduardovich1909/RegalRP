using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using LinqToDB;
using NeptuneEvo.Accounts.Autorization.Models;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Chars;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Localization;

namespace NeptuneEvo.Accounts.Autorization
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Accounts.Autorization.Repository");
        internal static readonly NeptuneEvo.Functions.RequestGate<string> LoginRequests = new NeptuneEvo.Functions.RequestGate<string>();

        public static async Task AutorizationAccount(ExtPlayer player, string loginOrEmail, string password)
        {
            /*Ban ban = Ban.Get1(player, login);
            if (ban != null)
            {
                if (ban.isHard && ban.CheckDate())
                {
                    Ban.BanMessageFormat(player, ban);
                    return;
                }
            }*/
            var testSpeedLoad = DateTime.Now;
            AutorizationEnum result = await InitAccount(player, loginOrEmail, password);
            if (result == AutorizationEnum.Authorized) LoadCharacter.Repository.Load(player, testSpeedLoad);
            else if (result == AutorizationEnum.LoadingError) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AuthorizWait), 3000);
            else if (result == AutorizationEnum.Already) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.AlreadyAuthorized), 3000);
            else if (result == AutorizationEnum.Refused) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IncorrectInput), 3000);
            else if (result == AutorizationEnum.SclubError) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.SocialClubDoesntCorrect), 3000);
            else if (result == AutorizationEnum.Error) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.ConnectError), 3000);
            else if (result == AutorizationEnum.Banned) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Аккаунт заблокирован.", 3000);
            //else if (result == AutorizationEnum.MaxSlots) Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "", 3000);
            //Log.Write($"{sessionData.Name} ({sessionData.SocialClubName} | {sessionData.RealSocialClub}) tryed to signin.");
        }

        public static Task<AutorizationEnum> InitAccount(ExtPlayer player, string loginOrEmail, string password) =>
            InitAccountCore(player, loginOrEmail, password, null);

        public static async Task ResumeAccount(ExtPlayer player, string token)
        {
            var session = player.GetSessionData();
            if (session == null || !session.IsConnect || player.IsAccountData()) return;
            var result = await InitAccountCore(player, session.AuntificationData.Login, null, token);
            if (result == AutorizationEnum.Authorized)
                LoadCharacter.Repository.Load(player, DateTime.Now);
            else if (result == AutorizationEnum.Refused || result == AutorizationEnum.SclubError || result == AutorizationEnum.Banned)
                Players.Session.Repository.Publish(player, null); // require explicit password next time
        }

        private static async Task<AutorizationEnum> InitAccountCore(ExtPlayer player, string loginOrEmail, string password, string token)
        {
            string heldLogin = null;
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null || !sessionData.IsConnect)
                    return AutorizationEnum.LoadingError;
                if (sessionData.RealHWID.Equals("NONE") || sessionData.RealSocialClub.Equals("NONE")) 
                    return AutorizationEnum.LoadingError;
                if (player.IsAccountData()) 
                    return AutorizationEnum.Already;
                if (Players.Queue.Repository.AddQueue(player)) 
                    return AutorizationEnum.MaxSlots;
                    
                var auntificationData = sessionData.AuntificationData;

                if (Main.ServerNumber != 0 && !auntificationData.IsCreateAccount)
                    return AutorizationEnum.SclubError;

                if (string.IsNullOrWhiteSpace(loginOrEmail) || loginOrEmail.Length > 100 || auntificationData.IsBlockAuth)
                    return AutorizationEnum.Refused;
                bool resume = token != null;
                string oldTokenHash = null;
                if (resume)
                {
                    if (!RememberToken.TryDigest(token, sessionData.RealSocialClub, sessionData.RealHWID, out oldTokenHash))
                        return AutorizationEnum.Refused;
                }
                else if (string.IsNullOrEmpty(password) || password.Length > 128) return AutorizationEnum.Refused;
                loginOrEmail = loginOrEmail.ToLowerInvariant();

                await using var db = new ServerBD("MainDB");//В отдельном потоке
                
                // Получаем модель пользователя по логину
                var account = await db.Accounts
                    .Where(v => (v.Login.ToLower() == loginOrEmail || v.Email.ToLower() == loginOrEmail) )
                    .FirstOrDefaultAsync();

                // Если база не вернула значение, то отправляем сброс
                if (account == null) return AutorizationEnum.Refused;
                bool needsUpgrade = false;
                if (!resume && !PasswordHash.Verify(password, account.Password, out needsUpgrade))
                    return AutorizationEnum.Refused;
                if (resume && !await db.Sessions.AnyAsync(x => x.Login == account.Login && x.Hash == oldTokenHash &&
                        x.OneTime && x.Data > DateTime.UtcNow))
                    return AutorizationEnum.Refused;
                
                if (Main.ServerNumber != 0 && !account.Socialclub.Equals(sessionData.RealSocialClub) && !account.Socialclub.Equals(sessionData.SocialClubName))
                    return AutorizationEnum.SclubError;
                
                string canonicalLogin = account.Login.ToLowerInvariant();
                if (!LoginRequests.TryEnter(canonicalLogin)) return AutorizationEnum.Already;
                heldLogin = canonicalLogin;
                if (!await db.Accounts.AnyAsync(v => v.Login == account.Login && v.Password == account.Password)) return AutorizationEnum.Refused;
                if (NeptuneEvo.Players.Disconnect.Repository.SavingAccounts.IsActive(canonicalLogin))
                    return AutorizationEnum.LoadingError;
                var banned = await db.Banned.AnyAsync(v => (v.Account.ToLower() == canonicalLogin ||
                    v.Socialclub == account.Socialclub) && v.Until > DateTime.Now && v.Ishard > 0);
                if (banned) return AutorizationEnum.Banned;

                if (needsUpgrade)
                {
                    var previousHash = account.Password;
                    var upgraded = PasswordHash.Hash(password);
                    int changed = await db.Accounts.Where(v => v.Login == account.Login && v.Password == previousHash)
                        .Set(v => v.Password, upgraded).UpdateAsync();
                    if (changed != 1) return AutorizationEnum.Refused;
                    account.Password = upgraded;
                }
                var target = Accounts.Repository.GetPlayerToLogin(account.Login);
                if (target != null)
                    return AutorizationEnum.Already;

                if (Players.Queue.Repository.AddQueue(player)) 
                    return AutorizationEnum.MaxSlots;
                
                /*if (Character.Repository.GetPlayers().Any(p => p.GetAccountData()?.Login == account.Login))
                    return AutorizationEnum.Already;*/
                    
                    
                if (!await NeptuneEvo.Database.Models.Money.FlushDonate(db, account.Login))
                    return AutorizationEnum.LoadingError;
                account.Redbucks = await db.Accounts.Where(v => v.Login == account.Login).Select(v => v.Redbucks).SingleAsync();

                //Удаляем таймер на авторизацию
                if (sessionData.TimersData.AutoDCTimer != null)
                {
                    Timers.Stop(sessionData.TimersData.AutoDCTimer);
                    sessionData.TimersData.AutoDCTimer = null;
                }

                var accountData = new AccountData
                {
                    Login = account.Login,
                    Email = account.Email,
                    EmailVerified = account.EmailVerified,
                    Password = account.Password,
                    HWID = sessionData.RealHWID,
                    IP = sessionData.Address,
                    SocialClub = account.Socialclub,
                    RedBucks = account.Redbucks,
                    VipLvl = account.Viplvl,
                    VipDate = account.Vipdate,

                    PresentGet = Convert.ToBoolean(account.Present),
                    RefPresentGet = Convert.ToBoolean(account.Refpresent),

                    RefferalId = account.RefferalId,

                    isSubscribe = account.IsSubscribe,
                    SubscribeEndTime = account.SubscribeEndTime,
                    SubscribeTime = account.SubscribeTime,

                    ReceivedAwardWeek = account.ReceivedAwardWeek,
                    ReceivedAwardDonate = account.ReceivedAwardDonate,

                    Unique = Donate.SetUnique(account.Unique),
                    
                    LastSelectCharUUID = account.LastSelectCharUUID,
                    
                    Ga = account.Ga,
                };

                //
                try
                {
                    accountData.PromoCodes = JsonConvert.DeserializeObject<List<string>>(account.Promocodes)??new List<string>();
                }
                catch
                {
                    accountData.PromoCodes = new List<string>();
                }
                //
                try
                {
                    accountData.BonusCodes = JsonConvert.DeserializeObject<List<string>>(account.Bonuscodes);
                }
                catch
                {
                    accountData.BonusCodes = new List<string>();
                }
                //
                List<int> Chars = new List<int>();
                try
                {
                    Chars = JsonConvert.DeserializeObject<List<int>>(account.Characters);
                }
                catch
                {
                    Chars = new List<int>() { -2, -2, -2, -2, -2, -2 };
                }

                accountData.Chars = new List<int>()
                {
                    account.Character1,
                    account.Character2,
                    account.Character3,
                };

                if (Main.ServerSettings.IsMerger)
                {
                    foreach (int i in Chars)
                    {
                        accountData.Chars.Add(i);
                    }
                }

                //
                try
                {
                    accountData.FreeCase = JsonConvert.DeserializeObject<int[]>(account.@case);         
                }
                catch
                {
                    accountData.FreeCase = new int[3] { 0, 0, 0 };
                }
                //
                try
                {
                    accountData.CollectionGifts = JsonConvert.DeserializeObject<List<int>>(account.CollectionGifts);
                }
                catch
                {
                    accountData.CollectionGifts = new List<int>();
                }

                try
                {
                    accountData.ReceivedAward = JsonConvert.DeserializeObject<List<int>>(account.ReceivedAward);
                    if (accountData.ReceivedAward.Count < 9) accountData.ReceivedAward.Add(0);
                    if (accountData.ReceivedAward.Count < 10) accountData.ReceivedAward.Add(0);
                    if (accountData.ReceivedAward.Count < 11) accountData.ReceivedAward.Add(0);
                    if (accountData.ReceivedAward.Count < 12) accountData.ReceivedAward.Add(0);
                    if (accountData.ReceivedAward.Count < 13) accountData.ReceivedAward.Add(0);
                    if (accountData.ReceivedAward.Count < 14) accountData.ReceivedAward.Add(0);
                }
                catch
                {
                    accountData.ReceivedAward = new List<int>() { 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
                }
                //
                if (DateTime.Now > accountData.SubscribeEndTime)
                {
                    accountData.isSubscribe = false;
                    // Preserve the durable next-claim timestamp across expiry/renewal.
                }

                if (!sessionData.IsConnect || player.GetSessionData() != sessionData || player.IsAccountData())
                    return AutorizationEnum.LoadingError;
                string rotatedToken = null;
                if (resume)
                {
                    rotatedToken = RememberToken.Generate();
                    if (!RememberToken.TryDigest(rotatedToken,sessionData.RealSocialClub,sessionData.RealHWID,out var nextHash) ||
                        !await NeptuneEvo.Database.RememberSessionStore.Rotate(db, account.Login, oldTokenHash, nextHash, account.Password, DateTime.UtcNow))
                        return AutorizationEnum.Refused;
                    if (!sessionData.IsConnect || player.GetSessionData() != sessionData || player.IsAccountData())
                        return AutorizationEnum.LoadingError;
                }
                if(NeptuneEvo.Core.OrganizationOptions.IsLoginPending(accountData.Login)||NeptuneEvo.Core.OrganizationLeader.IsLoginPending(accountData.Login)||NeptuneEvo.Core.GarageUpgrade.IsLoginPending(accountData.Login)||NeptuneEvo.Core.OrganizationUpgrade.IsLoginPending(accountData.Login)||NeptuneEvo.Core.OrganizationFleetPurchase.IsLoginPending(accountData.Login)||NeptuneEvo.Core.PersonalShowroom.IsLoginPending(accountData.Login))
                {accountData.PurchaseStateUncertain=true;sessionData.BalanceWritesOpen=false;}
                player.SetAccountData(accountData);
                if (resume) Players.Session.Repository.Publish(player, rotatedToken);
                
                if (!Main.TodayUniqueHWIDs.Contains(accountData.HWID)) 
                    Main.TodayUniqueHWIDs.Add(accountData.HWID);

                Main.SetUpEverything(player);//TODO

                //
                
                var ticks = Convert.ToInt64(DateTime.Now.Ticks - account.ExitDate.Ticks);

                if (ticks >= 1)
                {
                    var date = new DateTime(ticks);

                    if (date.Day > 20)
                        Utils.Analytics.HelperThread.AddEvent("login_returned_user", accountData.Email, accountData.Ga);
                    else
                        Utils.Analytics.HelperThread.AddEvent("login_current_user", accountData.Email, accountData.Ga);
                }
                //
                
                return AutorizationEnum.Authorized;
            }
            catch (Exception e)
            {
                Log.Write($"Authorization failed: {e.GetType().Name}", nLog.Type.Error);
                return AutorizationEnum.Error;
            }
            finally { if (heldLogin != null) LoginRequests.Exit(heldLogin); }
        }
    }
}
