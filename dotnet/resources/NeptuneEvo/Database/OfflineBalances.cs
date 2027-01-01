using System;
using System.Threading.Tasks;
using System.Linq;
using LinqToDB;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using global::Database;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Database
{
    // Offline mutation and login/character load share the same gate. Never update a
    // DB balance behind a live in-memory player; flush disconnected snapshots first.
    public static class OfflineBalances
    {
        private static readonly nLog Log = new nLog("Database.OfflineBalances");

        private static bool CharacterActive(int uuid) =>
            Main.PlayerUUIDToPlayerId.ContainsKey(uuid) ||
            Main.PlayerIdToEntity.Values.Any(p => p.GetCharacterData()?.UUID == uuid);
        private static bool AccountActive(string login) =>
            Main.PlayerIdToEntity.Values.Any(p => string.Equals(p.GetAccountData()?.Login,login,StringComparison.OrdinalIgnoreCase));

        public static async Task<bool> ChangeWallet(int uuid, int delta)
        {
            if (uuid <= 0 || delta == 0 || Core.Admin.IsServerStoping ||
                !Character.Load.Events.CharacterRequests.TryEnter(uuid)) return false;
            try
            {
                string login = Main.GetLoginFromUUID(uuid)?.ToLowerInvariant();
                if (string.IsNullOrEmpty(login) || CharacterActive(uuid) ||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(login)) return false;
                await using var db = new ServerBD("MainDB");
                if (!await Models.Money.FlushWallet(db, uuid)) return false;
                if (CharacterActive(uuid) || Players.Disconnect.Repository.SavingAccounts.IsActive(login)) return false;
                return await TransactionPersistence.ChangeWallet(db, uuid, delta);
            }
            catch (Exception e) { Log.Write($"Wallet adjustment failed: {e.GetType().Name}"); return false; }
            finally { Character.Load.Events.CharacterRequests.Exit(uuid); }
        }
        public static async Task<bool> SettlePayout(PayoutRow row)
        {
            int uuid=row.Uuid;
            if(uuid<=0||Core.Admin.IsServerStoping||!Character.Load.Events.CharacterRequests.TryEnter(uuid))return false;
            try
            {
                string login=Main.GetLoginFromUUID(uuid)?.ToLowerInvariant();
                if(string.IsNullOrEmpty(login)||CharacterActive(uuid)||Players.Disconnect.Repository.SavingAccounts.IsActive(login))return false;
                await using var db=new ServerBD("MainDB");
                if(!await Models.Money.FlushWallet(db,uuid)||CharacterActive(uuid)||Players.Disconnect.Repository.SavingAccounts.IsActive(login))return false;
                var balance=await db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Select(c=>c.Money).FirstOrDefaultAsync();
                return balance.HasValue&&PayoutStore.SettleWallet(db,row.Source,uuid,balance.Value,FinanceLedgerStore.AppendPayout).Applied;
            }
            catch(Exception e){Log.Write($"Offline payout failed: {e.GetType().Name}",nLog.Type.Error);return false;}
            finally{Character.Load.Events.CharacterRequests.Exit(uuid);}
        }
        public static async Task<bool> ChangeDonate(string login, int delta)
        {
            if (string.IsNullOrWhiteSpace(login) || login.Length > 50 || delta == 0 || Core.Admin.IsServerStoping) return false;
            login = login.ToLowerInvariant();
            if (!Accounts.Autorization.Repository.LoginRequests.TryEnter(login)) return false;
            try
            {
                if (AccountActive(login) ||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(login)) return false;
                await using var db = new ServerBD("MainDB");
                if (!await Models.Money.FlushDonate(db, login)) return false;
                if (AccountActive(login) ||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(login)) return false;
                return await TransactionPersistence.ChangeDonate(db, login, delta);
            }
            catch (Exception e) { Log.Write($"RB adjustment failed: {e.GetType().Name}"); return false; }
            finally { Accounts.Autorization.Repository.LoginRequests.Exit(login); }
        }
    }
}
