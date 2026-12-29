from pathlib import Path
root=Path('dotnet/resources/NeptuneEvo')
store=(root/'Database/OrganizationLeaderStore.cs').read_text()
runtime=(root/'Core/OrganizationLeader.cs').read_text()
rank=(root/'Organizations/Table/Rank/Repository.cs').read_text()
player=(root/'Organizations/Player/Repository.cs').read_text()
client=Path('src_client/table/org.js').read_text()
assert 'SetLeader(ExtPlayer player, int uuid) { }' in rank
assert 'server.org.main.leader.confirm' in runtime and 'leader.confirm' in client
assert 'FlushWallet' in runtime and 'FlushDonate' in runtime and 'CommitOfflineClear' in runtime
assert 'CharacterRequests.TryEnter(first)' in runtime and 'CharacterRequests.TryEnter(second)' in runtime
assert 'p.SetSharedData("leader",false)' in runtime and 'other?.SetSharedData("leader",true)' in runtime
assert 'SetSharedData("leader", organizationData.OwnerUUID == player.GetUUID())' in player
assert 'await db.Orgranks' not in rank
assert 'BeginTransaction(System.Data.IsolationLevel.ReadCommitted)' in store and 'db.Insert(r)!=1' in store
assert 'OrganizationLeader.RestorePending' in (root/'Main.cs').read_text()
for name in ['OrganizationDissolutionStore','OrganizationUpgradeStore','OrganizationFleetPurchaseStore','OrganizationOptionStore']:
    assert 'organization_leader_receipts' in (root/f'Database/{name}.cs').read_text()
print('Organization leader exact typed owner transfer, wallet writer and recovery source contract passed.')
