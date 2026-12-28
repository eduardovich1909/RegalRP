using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Accounts;
using System;

namespace NeptuneEvo.Players.Session
{
    public class Events : Script
    {
        [RemoteEvent("server.session.resume")]
        public void Resume(ExtPlayer player, string token)
        {
            var session = player.GetSessionData();
            if (session == null || !session.IsConnect || player.IsAccountData() || session.AuntificationData.IsBlockAuth ||
                Players.Queue.Repository.List.Contains(player)) return;
            if (!AttemptLimiter.TryAcquire("resume", session.Address, session.AuntificationData.Login, DateTime.UtcNow) ||
                !session.AuthRequests.TryEnter(0)) return;
            try
            {
                Trigger.SetTask(async () =>
                {
                    try { await Accounts.Autorization.Repository.ResumeAccount(player, token); }
                    catch { Repository.Publish(player, null); }
                    finally { session.AuthRequests.Exit(0); }
                });
            }
            catch { session.AuthRequests.Exit(0); }
        }

        [RemoteEvent("server.session.update")]
        public void UpdateSession(ExtPlayer player)
        {
            Repository.UpdateSession(player);
        }
    }
}