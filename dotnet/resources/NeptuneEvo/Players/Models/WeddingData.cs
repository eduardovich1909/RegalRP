using NeptuneEvo.Handles;
using System;

namespace NeptuneEvo.Players.Models
{
    // One server-owned intent, shared by the exact participants only after
    // the payer confirms. The dialog callback carries the unique token.
    public sealed class WeddingData
    {
        public readonly string Token=Guid.NewGuid().ToString("N");
        public ExtPlayer Payer,Partner;
        public int PayerUuid,PartnerUuid,Type,Surname,Price;
        public string PayerName,PartnerName;
        public DateTime Expires;
        public bool PayerAccepted;
    }
}
