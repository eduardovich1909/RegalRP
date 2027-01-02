using System.Collections.Generic;

namespace NeptuneEvo.Players.AdminPanel
{
    // The existing F2 consumer expects a 42-slot positional stats wire. Copy
    // it rather than changing the normal self/legacy admin inventory snapshot.
    // Always strip credentials and account/SIM numbers from this F6 route.
    internal static class AdminPanelStatsProjection
    {
        internal static List<object> Redact(List<object> source,bool money,bool wanted,bool punishment,bool property,bool staff,bool vip)
        {
            if(source==null||source.Count!=42)return null;
            var result=new List<object>(source);
            result[0]=null;  // account login
            result[18]=null; // phone/SIM number
            result[25]=null; // bank account number
            if(!money){result[26]=null;result[27]=null;}
            if(!wanted)result[40]=null;
            if(!punishment){result[3]=null;result[4]=null;}
            if(!property)for(int i=29;i<=38;i++)result[i]=null;
            if(!staff)result[13]=null;
            if(!vip){result[1]=null;result[2]=null;}
            return result;
        }
    }
}
