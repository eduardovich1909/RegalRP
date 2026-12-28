using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Accounts;
using NeptuneEvo.Players;
using NeptuneEvo.Functions;
using Redage.SDK;
using System;

namespace NeptuneEvo.Character.Load
{
    class Events : Script
    {
        private static readonly nLog Log = new nLog("Core.Character.Load");
        internal static readonly RequestGate<int> CharacterRequests = new RequestGate<int>();

        [RemoteEvent("selectchar")]
        public void ClientEvent_selectCharacter(ExtPlayer player, int uuid, int spawnid)
        {
            var session = player.GetSessionData();
            var account = player.GetAccountData();
            if (session == null || !session.IsConnect || account == null || player.IsCharacterData() ||
                !SecurityRules.ValidCharacterSelection(uuid, spawnid) || !account.Chars.Contains(uuid))
                return;
            if(Core.OfflineAdminClear.IsBlocked(uuid)||Fractions.Manager.IsMembershipBlocked(uuid))return;
            if (!session.CharacterLoadRequests.TryEnter(0)) return;
            if (!CharacterRequests.TryEnter(uuid))
            {
                session.CharacterLoadRequests.Exit(0);
                return;
            }
            try
            {
                Trigger.SetTask(async () =>
                {
                    try { await Repository.Load(player, uuid, spawnid); }
                    catch (Exception e) { Log.Write($"Character selection failed: {e.GetType().Name}", nLog.Type.Error); }
                    finally
                    {
                        CharacterRequests.Exit(uuid);
                        session.CharacterLoadRequests.Exit(0);
                    }
                });
            }
            catch (Exception e)
            {
                CharacterRequests.Exit(uuid);
                session.CharacterLoadRequests.Exit(0);
                Log.Write($"Character selection scheduling failed: {e.GetType().Name}", nLog.Type.Error);
            }
        }
    }
}
