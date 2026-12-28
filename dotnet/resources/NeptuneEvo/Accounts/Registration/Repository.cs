using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using LinqToDB;
using MySqlConnector;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Accounts.Registration.Models;
using NeptuneEvo.Core;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using NeptuneEvo.Functions;

namespace NeptuneEvo.Accounts.Registration
{
    class Repository
    {
        private static readonly nLog Log = new nLog("Accounts.Registration.Repository");
        private static readonly SemaphoreSlim RegistrationGate = new SemaphoreSlim(1, 1);

        public static void MessageError(ExtPlayer player, string message)
        {
            Trigger.ClientEvent(player, "client.registration.error", message);
        }

        public static Task<RegistrationEnum> Register(ExtPlayer player, string login, string pass_, string email, string promo_, string ga)
        {
            if (!SecurityRules.ValidRegistration(login,pass_,email)) return Task.FromResult(RegistrationEnum.DataError);
            return RegisterPrepared(player,login,PasswordHash.Hash(pass_),email,promo_,false);
        }

        internal static async Task<RegistrationEnum> RegisterPrepared(ExtPlayer player,string login,string passwordHash,string email,string promo_,bool emailVerified)
        {
            await RegistrationGate.WaitAsync();
            string heldLogin = null;
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null || !sessionData.IsConnect) return RegistrationEnum.LoadingError;
                if (player.IsAccountData()) return RegistrationEnum.LoadingError;
                if (sessionData.RealHWID.Equals("NONE") || sessionData.RealSocialClub.Equals("NONE")) return RegistrationEnum.LoadingError;
                if (!SecurityRules.ValidIdentity(login, email) || string.IsNullOrEmpty(passwordHash) || !passwordHash.StartsWith("pbkdf2-sha256$",StringComparison.Ordinal) || (promo_?.Length ?? 0) > 64) return RegistrationEnum.DataError;

                login = login.ToLowerInvariant();
                email = email.ToLowerInvariant();
                if (!Autorization.Repository.LoginRequests.TryEnter(login)) return RegistrationEnum.LoadingError;
                heldLogin = login;

                await using var db = new ServerBD("MainDB");

                var account = await db.Accounts
                    .Where(v => v.Login.ToLower() == login || v.Email.ToLower() == email || v.Socialclub == sessionData.SocialClubName || v.Socialclub == sessionData.RealSocialClub)
                    .FirstOrDefaultAsync();

                if (account != null)
                {
                    if (account.Login.ToLower() == login) return RegistrationEnum.UserReg;
                    if (account.Email.ToLower() == email) return RegistrationEnum.EmailReg;
                    if (Main.ServerNumber != 0 && (account.Socialclub == sessionData.SocialClubName || account.Socialclub == sessionData.RealSocialClub)) return RegistrationEnum.SocialReg;
                }
                promo_=(promo_??"").Trim().ToLowerInvariant();
                bool hasPromo=!string.IsNullOrEmpty(promo_)&&promo_!="noref";
                Main.PromoCodesData promoData=null;
                if(!hasPromo)promo_="noref";
                else
                {
                    if(promo_.Length>50)return RegistrationEnum.PromoError;
                    var keys=NeptuneEvo.Database.RewardStore.PromoKeys(db,promo_);
                    if(keys.Count!=1)return RegistrationEnum.PromoError;
                    var promoRow=await db.PromocodesNew.SingleAsync(x=>x.Promo==keys[0]);
                    if((promoRow.Rewardlimit??0)>0&&(promoRow.Rewardreceived??0)>=(promoRow.Rewardlimit??0))return RegistrationEnum.PromoLimitError;
                    Main.PromoCodes.TryGetValue(promo_,out promoData);
                }

                var accountData = new AccountData
                {
                    Password = passwordHash,
                    Login = login,
                    Email = email,
                    EmailVerified = emailVerified,
                    VipLvl = 0,
                    PromoCodes = new List<string>(),
                    BonusCodes = new List<string>(),
                    Chars = new List<int>()
                    {
                        -1,
                        -1,
                        -2,

                        -2,
                        -2,
                        -2,

                        -2,
                        -2,
                        -2
                    }, // -1 - empty slot, -2 - non-purchased slot
                    FreeCase = new int[3] { 0, 0, 0 },

                    HWID = sessionData.RealHWID,
                    IP = sessionData.Address,
                    SocialClub = sessionData.RealSocialClub,
                    Ga = ""
                };
                if (Main.MoneySettings.CreateVipLvl > 0)
                {
                    accountData.VipLvl = Main.MoneySettings.CreateVipLvl;
                    accountData.VipDate = DateTime.Now.AddDays(Main.MoneySettings.CreateVipDay);
                }
                accountData.RedBucks = Main.MoneySettings.CreateAccountRedBucks;
                accountData.PromoCodes.Add(promo_);
                accountData.Unique = Chars.Donate.SetUnique(null);
                
                var row = new global::Database.Accounts
                {
                    Login = accountData.Login,
                    Email = accountData.Email,
                    EmailVerified = accountData.EmailVerified,
                    Password = accountData.Password,
                    Hwid = accountData.HWID,
                    Ip = accountData.IP,
                    Socialclub = accountData.SocialClub,
                    Redbucks = accountData.RedBucks,
                    Viplvl = accountData.VipLvl,
                    Vipdate = accountData.VipDate,
                    Promocodes = JsonConvert.SerializeObject(accountData.PromoCodes),
                    Bonuscodes = JsonConvert.SerializeObject(accountData.BonusCodes),
                    Character1 = -1,
                    Character2 = -1,
                    Character3 = -2,
                    Characters = "[-2,-2,-2,-2,-2,-2]",
                    @case = JsonConvert.SerializeObject(accountData.FreeCase),
                    CollectionGifts = "[]",
                    ReceivedAward = JsonConvert.SerializeObject(accountData.ReceivedAward),
                    Unique = accountData.Unique,
                    Ga = "",
                    SubscribeEndTime = accountData.SubscribeEndTime,
                    SubscribeTime = accountData.SubscribeTime,
                    ExitDate = DateTime.Now
                };
                if (!await NeptuneEvo.Database.TransactionPersistence.Register(db, row, hasPromo?promo_:null))
                    return hasPromo?RegistrationEnum.PromoError:RegistrationEnum.Error;
                if (promoData != null) promoData.UsedTimes++;
                if (sessionData.TimersData.AutoDCTimer != null)
                {
                    Timers.Stop(sessionData.TimersData.AutoDCTimer);
                    sessionData.TimersData.AutoDCTimer = null;
                }
                if (!sessionData.IsConnect || player.GetSessionData() != sessionData || player.IsAccountData())
                    return RegistrationEnum.LoadingError;
                player.SetAccountData(accountData);
                Main.LoginToEmail[accountData.Login.ToLowerInvariant()] = accountData.Email;
                GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, $"Время начать?");
                
                Main.Usernames[accountData.Login] = accountData.Chars;
                
                if (WhiteList.Check(player, accountData.Login))
                {
                    LoadCharacter.Repository.Load(player, DateTime.Now, isReg: true);

                    Main.SetUpEverything(player);
                }
                
                return RegistrationEnum.Registered;
            }
            catch (Exception e)
            {
                Log.Write($"Register Exception: {e.ToString()}");
                return RegistrationEnum.Error;
            }
            finally
            {
                if(heldLogin!=null) Autorization.Repository.LoginRequests.Exit(heldLogin);
                RegistrationGate.Release();
            }
        }
    }
}
