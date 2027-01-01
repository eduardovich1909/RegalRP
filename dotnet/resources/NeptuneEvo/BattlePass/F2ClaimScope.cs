using System;

namespace NeptuneEvo.BattlePass
{
    // One session-owned, short-lived, single-use capability for a displayed snapshot.
    internal sealed class F2ClaimScope
    {
        private readonly object sync = new object();
        private string token;
        private int actor, season;
        private long issued;
        internal string Issue(int actor, int season, long now)
        {
            lock (sync)
            {
                this.actor=actor;this.season=season;issued=now;
                return token=Guid.NewGuid().ToString("N");
            }
        }
        internal bool Consume(string candidate,int actor,int season,long now)
        {
            lock(sync)
            {
                if(token==null||candidate!=token||this.actor!=actor||this.season!=season||
                    now<issued||now-issued>45000)return false;
                token=null;return true;
            }
        }
        internal void Clear(){lock(sync)token=null;}
    }
}
