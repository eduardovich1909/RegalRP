using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Models
{
    public class SelectData
    {
        public ExtPlayer SelectedPlayer { get; set; } = null;
        public int SelectedBiz { get; set; } = -1;
        public int TabletPropertyRequest { get; set; }
        public int TabletHouseId { get; set; } = -1;
        public int TabletHouseRequest { get; set; }
        public bool TabletHouseOwnsLock { get; set; }
        public System.Guid TabletBulkOrderToken { get; set; }
        public int TabletBulkOrderActor { get; set; }
        public int TabletBulkOrderBiz { get; set; }
        public int TabletBulkOrderRequest { get; set; }
        public System.DateTime TabletBulkOrderUntil { get; set; }
        public string TabletBulkOrderSnapshot { get; set; }

        public ExtVehicle SelectedVeh { get; set; } = null;
        public string SelectedProd { get; set; } = null;
    }
}
