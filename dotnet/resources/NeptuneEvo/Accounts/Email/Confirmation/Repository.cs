using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Accounts.Email.Confirmation
{
    public static class Repository
    {
        internal static async Task Start(ExtPlayer player,string email,string currentPassword)
        {
            var account=player.GetAccountData();var session=player.GetSessionData();
            if(account==null || session==null || !session.IsConnect)return;
            if(!Email.Repository.Proofs.Configured){Say(player,"Почтовый сервис недоступен.");return;}
            if(!SmtpMailTransport.ValidAddress(email)||!AttemptLimiter.TryAcquire("mail-confirm-password",session.Address,account.Login,DateTime.UtcNow))
            {Say(player,"Проверьте адрес почты и попробуйте позже.");return;}
            var passwordHash=account.Password;
            if(!PasswordHash.Verify(currentPassword,passwordHash,out _)){Say(player,"Текущий пароль неверен.");return;}
            email=email.ToLowerInvariant();
            if(account.EmailVerified && account.Email==email){Say(player,"Этот адрес уже подтверждён.");return;}
            if(!Email.Repository.AllowSend(player,email)){Say(player,"Попробуйте позже.");return;}
            await using var db=new ServerBD("MainDB");
            if(await db.Accounts.AnyAsync(x=>x.Login!=account.Login && x.Email.ToLower()==email))
            {Say(player,"Этот адрес недоступен.");return;}
            if(!Email.Repository.Live(player,session) || !await Email.Repository.Proofs.Send(session,Email.Repository.VerifyPurpose,email,
                new MailProof{Login=account.Login,Email=email,PreviousEmail=account.Email,PasswordHash=passwordHash}))
            {Say(player,"Не удалось отправить код.");return;}
            if(Email.Repository.Live(player,session)) Say(player,"Код отправлен на указанную почту. Он действует 15 минут.");
        }
        internal static async Task Finish(ExtPlayer player,string code)
        {
            var account=player.GetAccountData();var session=player.GetSessionData();
            if(account==null || session==null || !session.IsConnect)return;
            if(!Email.Repository.Proofs.TryConsume(session,Email.Repository.VerifyPurpose,code,out var proof) ||
                proof.Login!=account.Login || proof.PasswordHash!=account.Password)
            {Say(player,"Неверный или просроченный код.");return;}
            await using var db=new ServerBD("MainDB");
            if(!await NeptuneEvo.Database.EmailProofStore.Confirm(db,proof.Login,proof.PreviousEmail,proof.PasswordHash,proof.Email))
            {Say(player,"Не удалось подтвердить почту. Запросите новый код.");return;}
            account.Email=proof.Email;account.EmailVerified=true;
            Main.LoginToEmail[account.Login.ToLowerInvariant()]=account.Email;
            if(Email.Repository.Live(player,session))
            {
                Trigger.ClientEvent(player,"client.accountStore.emailVerified",account.Email,true);
                Say(player,"Почта подтверждена.");
            }
        }
        private static void Say(ExtPlayer player,string text)=>Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,text,5000);
    }
}
