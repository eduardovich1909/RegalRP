using GTANetworkAPI;
using System;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Models
{
    public class TaxiData
    {
        public ExtPlayer Driver { get; set; } = null;
        public ExtPlayer Passager { get; set; } = null;
        public Guid RideId { get; set; } = Guid.Empty;
        public ExtVehicle RideVehicle { get; set; }
    }
}
