using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Phone.Cars
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.cars.load")]
        public void GetData(ExtPlayer player, int request) => Repository.GetCarData(player,request);

        [RemoteEvent("server.phone.cars.familyGps")]
        public void FamilyGps(ExtPlayer player, int organizationId, string number) => Repository.LocateFamily(player,organizationId,number);
    }
}