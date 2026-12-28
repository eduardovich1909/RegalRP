using System;
using System.Linq;
using System.Threading.Tasks;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public static class EmailProofStore
    {
        public static async Task<bool> Confirm(ServerBD db,string login,string oldEmail,string expectedHash,string verifiedEmail)
        {
            if(string.IsNullOrEmpty(login) || string.IsNullOrEmpty(expectedHash) || string.IsNullOrWhiteSpace(verifiedEmail) || verifiedEmail.Length>100) return false;
            using var tx=db.BeginTransaction();
            if(await db.Accounts.AnyAsync(x=>x.Login!=login && x.Email.ToLower()==verifiedEmail.ToLower())) return false;
            if(await db.Accounts.Where(x=>x.Login==login && x.Email==oldEmail && x.Password==expectedHash)
                .Set(x=>x.Email,verifiedEmail).Set(x=>x.EmailVerified,true).UpdateAsync()!=1) return false;
            tx.Commit();
            return true;
        }

        public static async Task<bool> Reset(ServerBD db,string login,string email,string expectedHash,string replacement)
        {
            if(string.IsNullOrEmpty(expectedHash) || string.IsNullOrEmpty(replacement) || expectedHash==replacement) return false;
            using var tx=db.BeginTransaction();
            if(await db.Accounts.Where(x=>x.Login==login && x.Email==email && x.EmailVerified && x.Password==expectedHash)
                .Set(x=>x.Password,replacement).UpdateAsync()!=1) return false;
            await db.Sessions.Where(x=>x.Login==login).DeleteAsync();
            tx.Commit();
            return true;
        }
    }
}
