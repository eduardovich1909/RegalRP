using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;
using System;

namespace NeptuneEvo.Accounts.Recovery
{
    class Events : Script
    {
        [RemoteEvent("restorepass")]
        private void TryRecovery(ExtPlayer player,byte state,string loginOrCode,string newPassword)
        {
            var session=player.GetSessionData();
            if(session==null || !session.IsConnect || player.IsAccountData() || session.AuntificationData.IsBlockAuth ||
                (state!=0 && state!=1) || !session.AuthRequests.TryEnter(0)) return;
            try
            {
                Trigger.SetTask(async () =>
                {
                    try
                    {
                        if(state==0) await Repository.SendEmail(player,loginOrCode);
                        else await Repository.RecoveryPassword(player,loginOrCode,newPassword);
                    }
                    catch(Exception)
                    {
                        Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Восстановление недоступно. Попробуйте позже.",5000);
                        Trigger.ClientEvent(player,"restorepassstep",0);
                    }
                    finally{session.AuthRequests.Exit(0);}
                });
            }
            catch{session.AuthRequests.Exit(0);}
        }
    }
}
