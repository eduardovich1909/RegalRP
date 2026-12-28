using Database;
using LinqToDB;
using System.Linq;
using NeptuneEvo.Handles;
using NeptuneEvo.Core;
using System;
using System.Threading.Tasks;

namespace NeptuneEvo.Accounts.NewPassword
{
    class Repository
    {
        public static async Task<bool> ChangePassword(ExtPlayer player, string currentPass, string newPass)
        {
            var accountData = player.GetAccountData();
            if (accountData == null || !PasswordHash.IsValidNewPassword(newPass) ||
                !PasswordHash.Verify(currentPass, accountData.Password, out _)) return false;
            var hash = PasswordHash.Hash(newPass);
            await using var db = new ServerBD("MainDB");
            using var transaction = db.BeginTransaction();
            var changed = await db.Accounts.Where(a => a.Login == accountData.Login && a.Password == accountData.Password)
                .Set(a => a.Password, hash).UpdateAsync();
            if (changed != 1) return false;
            await db.Sessions.Where(a => a.Login == accountData.Login).DeleteAsync();
            transaction.Commit();
            accountData.Password = hash;
            NeptuneEvo.Players.Session.Repository.Publish(player, null);
            GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, "Смена пароля");
            return true;
        }
    }
}
