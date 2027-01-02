using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Phone.Gps
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.gps.refresh")]
        public void Refresh(ExtPlayer player,int request)=>Repository.Refresh(player,request);
        [RemoteEvent("server.tablet.property.waypoint")]
        public void TabletWaypoint(ExtPlayer player,string kind,int id)=>Repository.OnTabletPropertyWaypoint(player,kind,id);
        [RemoteEvent("gps.pointDefault")]
        public void OnPointDefault(ExtPlayer player, string name) => Repository.OnPointDefault(player, name);
    }
}