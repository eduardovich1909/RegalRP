using System;

namespace NeptuneEvo.Players.Models
{
    public class ChangeAutoNumber
    {
        public string Number1 { get; set; }
        public string Number2 { get; set; }
        public int VehicleId1 { get; }
        public int VehicleId2 { get; set; }
        public int OwnerUuid { get; }
        public DateTime Expires { get; }

        public ChangeAutoNumber(string number,int vehicleId,int ownerUuid)
        {
            Number1=number;VehicleId1=vehicleId;OwnerUuid=ownerUuid;
            Expires=DateTime.UtcNow.AddMinutes(2);
        }
    }
}
