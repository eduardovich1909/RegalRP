using System;

namespace NeptuneEvo.Core
{
    internal static class ReportAccessRules
    {
        internal static bool Staff(bool current,int rank,int minimum)=>current&&rank>0&&rank>=minimum;
        internal static bool Owns(int actor,int claimed,object session,object claimSession,bool samePlayer)=>
            actor>0&&actor==claimed&&session!=null&&ReferenceEquals(session,claimSession)&&samePlayer;
        internal static bool CanClaim(bool staff,int claimed,bool alreadyOwns)=>staff&&claimed==0&&!alreadyOwns;
        internal static bool Target(bool identified,bool current,int rank,int targetRank)=>identified&&current&&rank>0&&targetRank<=rank;
        internal static bool ValidAnswer(string value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=299;
    }
    internal sealed class ReportReadGate
    {
        private readonly object gate=new object();
        private long last=-1;
        private bool pending;
        internal bool TryStart(long now)
        {
            lock(gate)
            {
                if(pending||now<0||last>=0&&(now<last||now-last<4000))return false;
                last=now;pending=true;return true;
            }
        }
        internal void Complete(){lock(gate)pending=false;}
    }
}
