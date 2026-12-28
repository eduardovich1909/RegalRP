using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Models
{
    public class ItemsTrade
    {
        public ExtPlayer Target { get; set; }
        public string Id { get; }
        public int OwnerUuid {get;}
        public int OtherUuid {get;}
        public int Money { get; set; } = 0;
        public int Status { get; set; } = 0;
        public ItemsTrade(ExtPlayer Target,string id,int ownerUuid,int otherUuid)
        {
            this.Target = Target;Id=id;OwnerUuid=ownerUuid;OtherUuid=otherUuid;
        }
    }
}
