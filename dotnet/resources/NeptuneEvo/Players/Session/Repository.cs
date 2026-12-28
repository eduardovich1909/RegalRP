using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Handles;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Database;
using Redage.SDK;

namespace NeptuneEvo.Players.Session
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Players.Session");
        public static void Publish(ExtPlayer player, string token)
        {
            var session = player.GetSessionData();
            if (session == null || !session.IsConnect) return;
            session.IsSession = !string.IsNullOrEmpty(token);
            Trigger.ClientEvent(player, "client.session.token", token ?? "");
            Trigger.ClientEvent(player, "client.character.accountIsSession", session.IsSession);
        }

        public static void UpdateSession(ExtPlayer player)
        {
            var session = player.GetSessionData();
            var account = player.GetAccountData();
            if (session == null || !session.IsConnect || account == null || !player.IsCharacterData()) return;
            if (!session.AuthRequests.TryEnter(0)) return;
            try
            {
                Trigger.SetTask(async () =>
                {
                    try
                    {
                        if (!session.IsConnect || player.GetSessionData() != session || player.GetAccountData() != account) return;
                        await using var db = new ServerBD("MainDB");
                        if (session.IsSession)
                        {
                            await RememberSessionStore.Revoke(db, account.Login);
                            Publish(player, null);
                            Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, "Автоматический вход отключён.", 3000);
                            return;
                        }
                        // Refuse to mint from a stale password state.
                        if (!await db.Accounts.AnyAsync(x => x.Login == account.Login && x.Password == account.Password)) return;
                        string token = RememberToken.Generate();
                        if (!RememberToken.TryDigest(token, session.RealSocialClub, session.RealHWID, out var hash)) return;
                        if (!await RememberSessionStore.Issue(db, account.Login, hash, account.Password, DateTime.UtcNow)) return;
                        if (!session.IsConnect || player.GetSessionData() != session || player.GetAccountData() != account) return;
                        Publish(player, token);
                        Notify.Send(player, NotifyType.Info, NotifyPosition.BottomCenter, "Автоматический вход на этом устройстве сохранён на 30 дней.", 3000);
                    }
                    catch (Exception e) { Log.Write($"Remember session update failed: {e.GetType().Name}", nLog.Type.Error); }
                    finally { session.AuthRequests.Exit(0); }
                });
            }
            catch { session.AuthRequests.Exit(0); }
        }

        public static async Task DeleteSessions(ServerBD db)
        {
            try
            {
                // Legacy deterministic digests cannot authenticate and are removed.
                await db.Sessions.Where(s => s.Data <= DateTime.UtcNow || !s.Hash.StartsWith(RememberToken.Prefix)).DeleteAsync();
            }
            catch (Exception e) { Log.Write($"Expired session cleanup failed: {e.GetType().Name}", nLog.Type.Error); }
        }
    }
}
