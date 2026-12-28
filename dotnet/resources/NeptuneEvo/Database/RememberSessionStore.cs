using System;
using System.Linq;
using System.Threading.Tasks;
using global::Database;
using LinqToDB;
using NeptuneEvo.Accounts;

namespace NeptuneEvo.Database
{
    public static class RememberSessionStore
    {
        private static bool Valid(string login, string hash) =>
            !string.IsNullOrWhiteSpace(login) && login.Length <= 50 && RememberToken.IsDigest(hash);

        // Only called after password-backed account authorization. One remembered device per account.
        public static async Task<bool> Issue(ServerBD db, string login, string hash, string expectedPasswordHash, DateTime utcNow)
        {
            if (!Valid(login, hash)) return false;
            using var tx = db.BeginTransaction();
            // Lock the account row in the same order used by password changes.
            // A stale active session cannot mint credentials after a password reset.
            if (string.IsNullOrEmpty(expectedPasswordHash) ||
                await db.Accounts.Where(x => x.Login == login && x.Password == expectedPasswordHash)
                    .Set(x => x.Password, x => x.Password).UpdateAsync() != 1) return false;
            await db.Sessions.Where(x => x.Login == login).DeleteAsync();
            if (await db.InsertAsync(new Sessions { Login = login, Hash = hash, Data = utcNow.AddDays(RememberToken.Days), OneTime = true }) != 1)
                return false;
            tx.Commit();
            return true;
        }

        public static async Task<bool> Rotate(ServerBD db, string login, string oldHash, string newHash, string expectedPasswordHash, DateTime utcNow)
        {
            if (!Valid(login, oldHash) || !Valid(login, newHash) || oldHash == newHash) return false;
            using var tx = db.BeginTransaction();
            if (string.IsNullOrEmpty(expectedPasswordHash) ||
                await db.Accounts.Where(x => x.Login == login && x.Password == expectedPasswordHash)
                    .Set(x => x.Password, x => x.Password).UpdateAsync() != 1) return false;
            // The delete is an atomic consume: concurrent replay cannot succeed.
            if (await db.Sessions.Where(x => x.Login == login && x.Hash == oldHash &&
                    x.OneTime && x.Data > utcNow).DeleteAsync() != 1)
                return false;
            if (await db.InsertAsync(new Sessions { Login = login, Hash = newHash, Data = utcNow.AddDays(RememberToken.Days), OneTime = true }) != 1)
                return false;
            tx.Commit();
            return true;
        }

        public static async Task Revoke(ServerBD db, string login) =>
            await db.Sessions.Where(x => x.Login == login).DeleteAsync();
    }
}
