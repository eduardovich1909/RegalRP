using System.Linq;
using System.Threading.Tasks;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    // Persistence is kept independent of native game entities and tested against MariaDB.
    public static class TransactionPersistence
    {
        public static bool Transfer(ServerBD db, int sourceId, int destinationId, int sourceAfter, int destinationAfter)
        {
            if (sourceId <= 0 || destinationId <= 0 || sourceId == destinationId ||
                sourceAfter < 0 || destinationAfter < 0) return false;
            using var transaction = db.BeginTransaction();
            if (db.Money.Where(m => m.Id == sourceId).Set(m => m.Balance, sourceAfter).Update() != 1 ||
                db.Money.Where(m => m.Id == destinationId).Set(m => m.Balance, destinationAfter).Update() != 1)
                return false;
            transaction.Commit();
            return true;
        }

        public static async Task<bool> SetWallet(ServerBD db, int uuid, int amount)
        {
            if (uuid <= 0 || amount < 0) return false;
            return await db.Characters.Where(v => v.Uuid == uuid).Set(v => v.Money, amount).UpdateAsync() == 1;
        }

        public static async Task<bool> SetDonate(ServerBD db, string login, int amount)
        {
            if (string.IsNullOrWhiteSpace(login) || amount < 0) return false;
            using var tx = db.BeginTransaction();
            if (await db.Accounts.Where(v => v.Login.ToLower() == login.ToLowerInvariant())
                .Set(v => v.Redbucks, amount).UpdateAsync() != 1) return false;
            tx.Commit();
            return true;
        }

        // A single conditional SQL update avoids read/modify/write races and int overflow.
        // The caller must own the relevant offline/login gate and flush queued snapshots.
        public static async Task<bool> ChangeWallet(ServerBD db, int uuid, int delta)
        {
            if (uuid <= 0 || delta == 0) return false;
            long minimum = System.Math.Max(0L, -(long)delta);
            long maximum = System.Math.Min((long)int.MaxValue, (long)int.MaxValue - delta);
            return await db.Characters.Where(c => c.Uuid == uuid && !c.IsDelete && c.Money.HasValue &&
                        c.Money >= minimum && c.Money <= maximum)
                    .Set(c => c.Money, c => c.Money + delta).UpdateAsync() == 1;
        }

        public static async Task<bool> ChangeDonate(ServerBD db, string login, int delta)
        {
            if (string.IsNullOrWhiteSpace(login) || login.Length > 50 || delta == 0) return false;
            login = login.ToLowerInvariant();
            long minimum = System.Math.Max(0L, -(long)delta);
            long maximum = System.Math.Min((long)int.MaxValue, (long)int.MaxValue - delta);
            // Lock and verify the canonical row count before committing. A corrupt legacy
            // database can contain differently-cased duplicate login keys.
            using var tx = db.BeginTransaction();
            if (await db.Accounts.Where(a => a.Login.ToLower() == login && a.Redbucks >= minimum && a.Redbucks <= maximum)
                    .Set(a => a.Redbucks, a => a.Redbucks + delta).UpdateAsync() != 1) return false;
            if (await db.Accounts.CountAsync(a => a.Login.ToLower() == login) != 1) return false;
            tx.Commit();
            return true;
        }

        public static bool Exchange(ServerBD db, string login, int uuid, int donateAfter, int walletAfter)
        {
            if (string.IsNullOrWhiteSpace(login) || login.Length > 50 || uuid <= 0 ||
                donateAfter < 0 || walletAfter < 0) return false;
            using var tx = db.BeginTransaction();
            if (db.Accounts.Where(a=>a.Login.ToLower()==login.ToLowerInvariant())
                    .Set(a=>a.Redbucks,donateAfter).Update()!=1 ||
                db.Characters.Where(c=>c.Uuid==uuid && !c.IsDelete)
                    .Set(c=>c.Money,walletAfter).Update()!=1) return false;
            tx.Commit();
            return true;
        }

        public static async Task DeleteItem(ServerBD db, int itemId)
        {
            if (itemId <= 0) throw new System.ArgumentOutOfRangeException(nameof(itemId));
            using var transaction = db.BeginTransaction();
            // Idempotent for retry after commit; the note and item disappear together.
            await db.ItemsData.Where(item => item.AutoId == itemId).DeleteAsync();
            await db.Notes.Where(note => note.ItemId == itemId).DeleteAsync();
            transaction.Commit();
        }

        public static async Task<bool> Register(ServerBD db,global::Database.Accounts account,string promo)
        {
            string exactPromo=null;
            if(!string.IsNullOrEmpty(promo))
            {
                if(promo.Length>50)return false;
                var keys=RewardStore.PromoKeys(db,promo);
                if(keys.Count!=1)return false;
                exactPromo=keys[0];
            }
            using var transaction=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(exactPromo!=null)
            {
                var query=db.PromocodesNew.Where(p=>p.Promo==exactPromo);
                if(await query.Set(p=>p.Used,p=>p.Used).UpdateAsync()!=1)return false;
                var row=await query.SingleAsync();
                if((row.Rewardlimit??0)>0&&(row.Rewardreceived??0)>=(row.Rewardlimit??0)||(row.Used??0)==ulong.MaxValue)return false;
                if(await query.Set(p=>p.Used,(row.Used??0)+1).UpdateAsync()!=1)return false;
            }
            if(await db.InsertAsync(account)!=1)return false;
            transaction.Commit();return true;
        }
    }
}
