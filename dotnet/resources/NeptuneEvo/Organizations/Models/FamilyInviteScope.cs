using System;

namespace NeptuneEvo.Organizations.Models
{
    // Exact actor identity, independent of the player's reusable runtime ID.
    internal sealed class FamilyInviteActor
    {
        internal readonly int Uuid;
        internal readonly object Entity,Account,Character,Session;
        internal FamilyInviteActor(int uuid,object entity,object account,object character,object session)
        {
            Uuid=uuid;Entity=entity;Account=account;Character=character;Session=session;
        }
        internal bool Matches(FamilyInviteActor actor)=>actor!=null&&Uuid>0&&Uuid==actor.Uuid&&Entity!=null&&Account!=null&&Character!=null&&Session!=null&&
            ReferenceEquals(Entity,actor.Entity)&&ReferenceEquals(Account,actor.Account)&&ReferenceEquals(Character,actor.Character)&&ReferenceEquals(Session,actor.Session);
    }
    internal sealed class FamilyInviteScope
    {
        internal readonly Guid Token=Guid.NewGuid();
        internal readonly DateTime ExpiresUtc;
        internal readonly FamilyInviteActor Inviter,Recipient;
        internal readonly int OrganizationId;
        internal readonly object Organization,InviterMembership;
        internal FamilyInviteScope(FamilyInviteActor inviter,FamilyInviteActor recipient,int organizationId,object organization,object inviterMembership,DateTime issuedUtc)
        {
            Inviter=inviter;Recipient=recipient;OrganizationId=organizationId;Organization=organization;InviterMembership=inviterMembership;
            ExpiresUtc=issuedUtc.AddMinutes(2);
        }
        internal bool MatchesRecipient(FamilyInviteActor actor)=>Recipient.Matches(actor);
        internal bool MatchesInviter(FamilyInviteActor actor)=>Inviter.Matches(actor);
    }
    internal sealed class FamilyInviteSlot
    {
        private readonly object gate=new object();
        private FamilyInviteScope current;
        internal void Replace(FamilyInviteScope offer){lock(gate)current=offer;}
        internal bool TryTake(Guid token,FamilyInviteActor recipient,DateTime now,out FamilyInviteScope offer)
        {
            lock(gate)
            {
                offer=null;
                if(token==Guid.Empty||current==null||current.Token!=token||!current.MatchesRecipient(recipient))return false;
                var candidate=current;current=null; // exact decline/accept/expiry consumes only this ticket
                if(now>=candidate.ExpiresUtc)return false;
                offer=candidate;return true;
            }
        }
    }
}
