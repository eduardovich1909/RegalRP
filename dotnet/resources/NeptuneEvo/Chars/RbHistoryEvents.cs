using System;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Players;
using NeptuneEvo.Database;
using Redage.SDK;
using Newtonsoft.Json;
using global::Database;

namespace NeptuneEvo.Chars
{
    public class RbHistoryEvents : Script
    {
        private static readonly nLog Log=new nLog("Chars.RbHistory");
        [RemoteEvent("server.regal.rbHistory.load")]
        public void Read(ExtPlayer player,int request,int actor,int direction,string search,string cursor)
        {
            if(player==null||!player.Exists||request<=0||actor<=0||(direction!=1&&direction!=-1)||
                search==null||search.Length>64||cursor==null||cursor.Length>19)return;
            void Error(){if(player.Exists)Trigger.ClientEvent(player,"client.regal.rbHistory.error",request,actor,direction);}
            try
            {
                var session=player.GetSessionData();var account=player.GetAccountData();var character=player.GetCharacterData();
                bool Valid()=>player.Exists&&session!=null&&account!=null&&character!=null&&character.UUID==actor&&
                    ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetAccountData(),account)&&ReferenceEquals(player.GetCharacterData(),character)&&
                    session.IsConnect&&session.LoggedIn&&character.IsSpawned&&ReferenceEquals(Main.GetPlayerByUUID(actor),player);
                if(!Valid()||!(direction==1?session.RbCreditHistoryRequests:session.RbDebitHistoryRequests).TryStart(Environment.TickCount64,out _)){Error();return;}
                // No global actor lock held during DB query. Revalidate exact
                // session and actor identity immediately before publishing.
                using var db=new ServerBD("MainDB");
                var result=RbHistoryStore.ReadOwned(db,account.Login,actor,direction,search,cursor);
                lock(Character.Change.Repository.Gate)
                {
                    if(!Valid())return;
                    if(result==null){Error();return;}
                    Trigger.ClientEvent(player,"client.regal.rbHistory.result",request,actor,direction,JsonConvert.SerializeObject(result));
                }
            }
            catch(Exception e){Log.Write($"RB history read failed: {e.GetType().Name}",nLog.Type.Warn);Error();}
        }
    }
}
