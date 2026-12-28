using System;
using System.Linq;
using Database;
using LinqToDB;
using Localization;
using MySqlConnector;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using Redage.SDK;

namespace NeptuneEvo.Players.Phone.Messages.PromoCode
{
    public class Repository
    {
        public static string Enter(ExtPlayer player, string text)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) 
                return String.Empty;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) 
                return String.Empty;
            
            var accountData = player.GetAccountData();
            if (accountData == null)
                return String.Empty;

            if(string.IsNullOrWhiteSpace(text)||text.Length>64)return LangFunc.GetText(LangType.Ru,DataName.NoCodeThisServ);
            var uuid = 0;
            text=text.Trim().ToLowerInvariant();
            if(!int.TryParse(text,out uuid))
            {
                lock(accountData)
                {
                    if(!sessionData.IsConnect||!sessionData.BalanceWritesOpen)return String.Empty;
                    try
                    {
                        using var db=new ServerBD("MainDB");
                        var result=NeptuneEvo.Database.RewardStore.SelectPromo(db,accountData.Login,characterData.UUID,text);
                        if(result.Status==NeptuneEvo.Database.RewardStatus.Applied)
                        {
                            accountData.PromoCodes=result.Codes;
                            if(Main.PromoCodes.TryGetValue(text,out var cached))cached.UsedTimes=result.Used;
                            return LangFunc.GetText(LangType.Ru,DataName.PromoAddedToAcc);
                        }
                        if(result.Status==NeptuneEvo.Database.RewardStatus.Already)return LangFunc.GetText(LangType.Ru,DataName.AlreadyPromoEntered);
                        if(result.Status==NeptuneEvo.Database.RewardStatus.Exhausted)return "Лимит наград промокода исчерпан.";
                        if(result.Status!=NeptuneEvo.Database.RewardStatus.Missing&&text.Length<=50)return "Не удалось активировать промокод.";
                    }
                    catch(Exception e)
                    {
                        Debugs.Repository.Exception(e);
                        return "Не удалось подтвердить промокод. Перезайдите и проверьте его статус.";
                    }
                }
                if(Main.RefCodes.TryGetValue(text,out uuid))return RegisterReferral(player,uuid,text);
                return LangFunc.GetText(LangType.Ru,DataName.NoCodeThisServ);
            }
            return RegisterReferral(player,uuid,text);
        }

        private static string RegisterReferral(ExtPlayer player,int uuid,string text)
        {
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null)return String.Empty;
            lock(account)
            {
                if(account.RefferalId!=0||account.RefPresentGet)
                    return LangFunc.GetText(LangType.Ru,DataName.RefCodeAlreadyUsed);
                if(uuid<=0||!Main.UUIDs.Contains(uuid))
                    return LangFunc.GetText(LangType.Ru,DataName.NoCodeThisServ);
                if(account.Chars.Contains(uuid))
                    return LangFunc.GetText(LangType.Ru,DataName.CantEnterPromoPersa);
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!NeptuneEvo.Database.ReferralStore.Register(db,account.Login,character.UUID,Main.GetLoginFromUUID(uuid),uuid,session.Name,text,DateTime.Now))
                        return "Не удалось активировать реферальный код. Проверьте код или повторите позже.";
                    account.RefferalId=uuid;
                    return LangFunc.GetText(LangType.Ru,DataName.RefCodeUsed,text);
                }
                catch(Exception e)
                {
                    Debugs.Repository.Exception(e);
                    return "Не удалось подтвердить реферальный код. Перезайдите и проверьте его статус.";
                }
            }
        }
    }
}
