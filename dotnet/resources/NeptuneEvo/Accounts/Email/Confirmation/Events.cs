using System;
using System.Threading.Tasks;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;

namespace NeptuneEvo.Accounts.Email.Confirmation
{
    public class Events : Script
    {
        [RemoteEvent("server.email.confirm")]
        public void EmailConfirm(ExtPlayer player,string email,string currentPassword) =>
            Run(player,()=>Repository.Start(player,email,currentPassword));
        [RemoteEvent("server.email.verify")]
        public void EmailVerify(ExtPlayer player,string code) => Run(player,()=>Repository.Finish(player,code));
        private static void Run(ExtPlayer player,Func<Task> action)
        {
            var session=player.GetSessionData();
            if(session==null || !session.IsConnect || player.GetAccountData()==null || !session.AuthRequests.TryEnter(0))return;
            try
            {
                Trigger.SetTask(async ()=>
                {
                    try{await action();}
                    catch(Exception){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Почтовый сервис недоступен. Попробуйте позже.",5000);}
                    finally{session.AuthRequests.Exit(0);}
                });
            }
            catch{session.AuthRequests.Exit(0);}
        }
    }
}
