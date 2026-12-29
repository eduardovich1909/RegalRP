using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Phone.Gps
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.gps.refresh")]
        public void Refresh(ExtPlayer player,int request)=>Repository.Refresh(player,request);
        [RemoteEvent("gps.pointDefault")]
        public void OnPointDefault(ExtPlayer player, string name) => Repository.OnPointDefault(player, name);
    }
}