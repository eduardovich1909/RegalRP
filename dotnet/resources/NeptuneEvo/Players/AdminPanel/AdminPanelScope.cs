using System;

namespace NeptuneEvo.Players.AdminPanel
{
    // Identity proof is only constructed server-side. All four game objects
    // must still be the same instances, not merely equal player IDs.
    internal sealed class AdminPanelIdentity
    {
        private readonly object entity,account,character,session;
        private readonly int networkId,uuid;
        internal AdminPanelIdentity(object entity,object account,object character,object session,int networkId,int uuid)
        {this.entity=entity;this.account=account;this.character=character;this.session=session;this.networkId=networkId;this.uuid=uuid;}
        internal bool Matches(object candidate,object candidateAccount,object candidateCharacter,object candidateSession,int id,int stableId)=>
            entity!=null&&account!=null&&character!=null&&session!=null&&uuid>0&&networkId>=0&&ReferenceEquals(entity,candidate)&&
            ReferenceEquals(account,candidateAccount)&&ReferenceEquals(character,candidateCharacter)&&ReferenceEquals(session,candidateSession)&&networkId==id&&uuid==stableId;
        internal bool Matches(AdminPanelIdentity other)=>other!=null&&Matches(other.entity,other.account,other.character,other.session,other.networkId,other.uuid);
    }

    internal sealed class AdminPanelScope
    {
        private readonly AdminPanelIdentity identity;
        private readonly long issued;
        internal string Token {get;}=Guid.NewGuid().ToString("N");
        private readonly object gate=new object();
        private string pendingToken,pendingAction,pendingTarget,pendingArgs;
        private long pendingAt;
        internal AdminPanelScope(AdminPanelIdentity identity,long now){this.identity=identity;issued=now;}
        private bool Alive(long now)=>now>=issued&&now-issued<120000;
        internal bool Matches(string token,AdminPanelIdentity current,long now)=>token==Token&&Alive(now)&&identity.Matches(current);
        internal string Issue(string action,string target,string args,long now)
        {
            lock(gate)
            {
                if(!Alive(now)||string.IsNullOrEmpty(action)||target==null||args==null)return null;
                pendingToken=Guid.NewGuid().ToString("N");pendingAction=action;pendingTarget=target;pendingArgs=args;pendingAt=now;
                return pendingToken;
            }
        }
        internal bool Consume(string token,string action,string target,string args,long now)
        {
            lock(gate)
            {
                if(!Alive(now)||pendingToken==null||token!=pendingToken||now<pendingAt||now-pendingAt>=20000||
                    action!=pendingAction||target!=pendingTarget||args!=pendingArgs)return false;
                pendingToken=null;pendingAction=null;pendingTarget=null;pendingArgs=null;return true;
            }
        }
    }
}
