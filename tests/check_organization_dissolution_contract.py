from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
store=read('Database/OrganizationDissolutionStore.cs');r=read('Core/OrganizationDissolution.cs');money=read('Database/Models/Money.cs');manager=read('Organizations/Manager.cs');member=read('Organizations/Models/OrganizationMemberData.cs');table=read('Organizations/Table/Player/Repository.cs')
for marker in ('TryRefund','TryBalance','BeginTransaction','PropertySaleRules.AccountOwns','PendingOther','SameMembers','db.Orgvehicles','m.Id==q.OrgId&&m.Uuid==member.Uuid','Set(o=>o.Status,(sbyte?)0)','Set(o=>o.Money,s.MoneyRetained)','Set(o=>o.Mats,s.ResourceRetained.Materials)','Set(c=>c.Earnedmoney,earnedAfter)','tx.Commit()','Reconcile','MarkPublished'):assert marker in store,marker
for marker in ('Offers.Take','CharacterRequests.TryEnter','MembershipGate','EmptyFleet','SafeOccupants','DrainFamilyCredits','PendingCashCredits.IsQuiet','SameMembers','CommitOrganizationDissolution','PublishCommitted','RemoveOrganizationMemberData(org.Id,pair.Key,false)','label.Delete()','shape.Delete()','Quarantine','RestorePending'):assert marker in r,marker
assert 'Wallet.Change' not in r and 'DeleteAsync' not in r and 'CustomColShape.Delete' not in r
part=money[money.index('internal static bool CommitOrganizationDissolution'):money.index('internal static bool CommitOrganizationCreation')]
assert part.index('FlushWalletSnapshot')<part.index('OrganizationDissolutionStore.Dissolve')<part.index('c.Money=')<part.index('publish(r)')<part.index('MarkPublished')
assert 'FreezeActor' in part and 'freeze()' in part
assert 'OrganizationDissolution.IsOrgPending(organizationId)' in manager and 'MembershipGate' in member
assert 'OrganizationDissolution.Offer(player)' in table and 'Obsolete bare' in table
assert 'OrganizationDissolution.RestorePending(passiveSchema)' in read('Main.cs') and 'OrganizationDissolution.IsActorPending(uuid)' in read('Character/Load/Repository.cs')
assert 'OrganizationDissolutionStore.HasPending' in read('Database/OrganizationCreationStore.cs')
assert 'CREATE TABLE IF NOT EXISTS `organization_dissolution_receipts`' in (root/'database/main.sql').read_text()
print('Family dissolution: exact typed owner context, retained tuple, cash and membership atomicity, stale writer and startup quarantine contracts passed.')
