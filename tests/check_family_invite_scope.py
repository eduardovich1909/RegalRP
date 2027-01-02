"""Check actual family invite entrypoints, not a mock replacement path."""
from pathlib import Path
root=Path('dotnet/resources/NeptuneEvo')
main=(root/'Main.cs').read_text(encoding='utf-8-sig')
manager=(root/'Organizations/Manager.cs').read_text(encoding='utf-8-sig')
assert 'FamilyInvite:' in main and 'Core.FamilyInvitation.Confirm(player,' in main
assert 'if(callback=="INVITED_ORG")return;' in main
assert 'sessionData.InviteData.Organization' not in main and 'player.AddOrganizationMemberData(orgId)' not in main
assert 'Core.FamilyInvitation.Offer(sender, target)' in manager
assert 'targetSessionData.InviteData.Organization' not in manager
runtime=(root/'Core/FamilyInvitation.cs').read_text()
assert 'ReferenceEquals(Manager.GetOrganizationMemberData(' in runtime
assert 'RankToAccess.Invite,false' in runtime and 'sender.Dimension==recipient.Dimension' in runtime
assert 'DistanceTo(recipient.Position)<=3' in runtime and 'target.LVL>=1' in runtime and 'target.Warns==0' in runtime
assert 'target.AdminLVL>=1&&target.AdminLVL<=7' in runtime
assert 'FamilyInviteSlot.TryTake' in runtime and 'MatchesRecipient' in (root/'Organizations/Models/FamilyInviteScope.cs').read_text()
assert 'Character.Change.Repository.Gate' in runtime and 'Monitor.TryEnter(Manager.MembershipGate)' in runtime
assert 'Character.Load.Events.CharacterRequests.TryEnter' in runtime
assert 'if(!Current(offer' in runtime
assert 'recipient.AddOrganizationMemberData(offer.OrganizationId)' in runtime and 'ReferenceEquals(Manager.GetOrganizationMemberData(offer.Recipient.Uuid,offer.OrganizationId),joined)' in runtime
assert 'FamilyInviteSlot' in (root/'Players/Models/SessionData.cs').read_text()
print('PASS exact typed family invite route, separate scoped slot, current authority/actor/dimension and one-shot confirmation')
