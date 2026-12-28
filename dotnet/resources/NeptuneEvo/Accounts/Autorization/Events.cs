using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;
using System;
using System.Threading.Tasks;

namespace NeptuneEvo.Accounts.Autorization
{
    class Events : Script
    {
        private static readonly nLog Log = new nLog("Accounts.Autorization.Events");

        [RemoteEvent("signin")]
        private void TryAutorize(ExtPlayer player, string loginOrEmail, string password)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null || !sessionData.IsConnect) return;
            
            if (sessionData.AuntificationData.IsBlockAuth || string.IsNullOrEmpty(password) || password.Length > 128 ||
                !AttemptLimiter.TryAcquire("signin", sessionData.Address, loginOrEmail, DateTime.UtcNow)) return;
            if (Players.Queue.Repository.List.Contains(player))
                return;
            
            if (!sessionData.AuthRequests.TryEnter(0)) return;
            try
            {
                Trigger.SetTask(async () =>
                {
                    try { await Repository.AutorizationAccount(player, loginOrEmail, password); }
                    catch (Exception e) { Log.Write($"Authorization failed: {e.GetType().Name}", nLog.Type.Error); }
                    finally { sessionData.AuthRequests.Exit(0); }
                });
            }
            catch { sessionData.AuthRequests.Exit(0); }

        }
    }
}
