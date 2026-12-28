using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Accounts.Recovery
{
    internal static class Repository
    {
        private static void Reply(ExtPlayer player,int step,string text)
        {
            Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,text,5000);
            Trigger.ClientEvent(player,"restorepassstep",step);
        }
        internal static async Task SendEmail(ExtPlayer player,string login)
        {
            var session=player.GetSessionData();
            if(session==null || !session.IsConnect || player.IsAccountData()) return;
            if(!Email.Repository.Proofs.Configured){Reply(player,0,"Почтовый сервис недоступен. Обратитесь в поддержку.");return;}
            if(string.IsNullOrWhiteSpace(login)||login.Length>50 || !AttemptLimiter.TryAcquire("mail-recovery",session.Address,login,DateTime.UtcNow,2))
            {Reply(player,0,"Попробуйте позже.");return;}
            login=login.ToLowerInvariant();
            await using var db=new ServerBD("MainDB");
            var account=await db.Accounts.FirstOrDefaultAsync(x=>x.Login.ToLower()==login && x.EmailVerified);
            if(account!=null && (account.Socialclub==session.RealSocialClub || account.Socialclub==session.SocialClubName) &&
                Email.Repository.Live(player,session) && Email.Repository.AllowSend(player,account.Email))
                await Email.Repository.Proofs.Send(session,Email.Repository.ResetPurpose,account.Email,
                    new Email.MailProof{Login=account.Login,Email=account.Email,PasswordHash=account.Password});
            if(Email.Repository.Live(player,session))
                Reply(player,1,"Если аккаунт подходит для восстановления, код поступит на подтверждённую почту.");
        }
        internal static async Task RecoveryPassword(ExtPlayer player,string code,string newPassword)
        {
            var session=player.GetSessionData();
            if(session==null || !session.IsConnect || player.IsAccountData())return;
            if(!PasswordHash.IsValidNewPassword(newPassword)){Reply(player,1,"Пароль должен содержать от 10 до 128 символов.");return;}
            if(!Email.Repository.Proofs.TryConsume(session,Email.Repository.ResetPurpose,code,out var proof))
            {Reply(player,1,"Неверный или просроченный код. При необходимости запросите новый.");return;}
            var canonical=proof.Login.ToLowerInvariant();
            if(!Autorization.Repository.LoginRequests.TryEnter(canonical)){Reply(player,0,"Попробуйте позже и запросите новый код.");return;}
            try
            {
                if(Accounts.Repository.GetPlayerToLogin(proof.Login)!=null || !Email.Repository.Live(player,session))
                {Reply(player,0,"Выйдите из аккаунта на другом устройстве и запросите новый код.");return;}
                await using var db=new ServerBD("MainDB");
                bool reset=await NeptuneEvo.Database.EmailProofStore.Reset(db,proof.Login,proof.Email,proof.PasswordHash,PasswordHash.Hash(newPassword));
                if(reset){Players.Session.Repository.Publish(player,null);Reply(player,3,"Пароль изменён. Войдите с новым паролем.");}
                else Reply(player,0,"Не удалось изменить пароль. Запросите новый код.");
            }
            finally{Autorization.Repository.LoginRequests.Exit(canonical);}
        }
    }
}
