using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Accounts.Registration.Models;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Accounts.Email.Registration
{
    public static class Repository
    {
        public static async Task<RegistrationEnum> Verification(ExtPlayer player,string login,string password,string email,string promo)
        {
            var session=player.GetSessionData();
            if(session==null || !session.IsConnect || player.IsAccountData() || session.RealHWID=="NONE" || session.RealSocialClub=="NONE") return RegistrationEnum.LoadingError;
            if(!SecurityRules.ValidRegistration(login,password,email) || (promo?.Length??0)>64) return RegistrationEnum.DataError;
            if(!Email.Repository.Proofs.Configured) return RegistrationEnum.MailUnavailable;
            login=login.ToLowerInvariant(); email=email.ToLowerInvariant();
            if(!Email.Repository.AllowSend(player,email)) return RegistrationEnum.LoadingError;
            await using var db=new ServerBD("MainDB");
            if(await db.Accounts.AnyAsync(x=>x.Login.ToLower()==login)) return RegistrationEnum.UserReg;
            if(await db.Accounts.AnyAsync(x=>x.Email.ToLower()==email)) return RegistrationEnum.EmailReg;
            if(Main.ServerNumber!=0 && await db.Accounts.AnyAsync(x=>x.Socialclub==session.RealSocialClub || x.Socialclub==session.SocialClubName)) return RegistrationEnum.SocialReg;
            var proof=new MailProof{Login=login,Email=email,PasswordHash=PasswordHash.Hash(password),Promo=promo};
            if(!Email.Repository.Live(player,session) || !await Email.Repository.Proofs.Send(session,Email.Repository.RegisterPurpose,email,proof))
                return RegistrationEnum.MailUnavailable;
            if(!Email.Repository.Live(player,session)) return RegistrationEnum.LoadingError;
            Trigger.ClientEvent(player,"client.registration.sendEmail");
            return RegistrationEnum.Registered;
        }
    }
}
