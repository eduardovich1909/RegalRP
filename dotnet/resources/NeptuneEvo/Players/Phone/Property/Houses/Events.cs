using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Phone.Property.House
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.house.load")]
        public void GetHouseData(ExtPlayer player,int houseId) => Repository.GetHouseData(player,houseId);
        [RemoteEvent("server.tablet.house.load")]
        public void GetTabletHouseData(ExtPlayer player,int houseId,int request)
        { if(request>0)Repository.GetHouseData(player,houseId,request); }
        [RemoteEvent("server.tablet.house.close")]
        public void CloseTablet(ExtPlayer player,int houseId,int request)=>Repository.CloseTablet(player,houseId,request);
    }
}