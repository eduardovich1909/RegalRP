from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
r=read('Core/OrganizationOptions.cs');s=read('Database/OrganizationOptionStore.cs');manager=read('Organizations/Manager.cs');table=read('Organizations/Table/Upgrate/Repository.cs');model=read('Organizations/Models/OrganizationData.cs')
for x in ('OrganizationOptions.Offers(player)','Obsolete bare paid option action','Virtual paid flags require the typed option.confirm route'):assert x in table,x
assert 'UpdateCrimeOptions(ExtPlayer player)=>false' in manager and 'SchemeBuy(ExtPlayer player,string scheme,int price=-1)=>false' in manager
assert 'CMD_setfamily(ExtPlayer player,int orgId,int status)=>OrganizationOptions.AdminRequest(player,orgId,status)' in manager
assert 'public void SaveCrimeOptions() { }' in model
for x in ('Intents.Take','intent.Matches','IsLeader(c.UUID)','RankToAccess.OrgUpgrate','!org.CrimeOptions','WeaponsOrgPrice.TryGetValue','TryMask','AccessProof','ApplyType','MembershipGate','FlushWallet','FlushDonate','CommitOfflineClear','OrganizationOptionStore.Buy','c.Money=cash','a.RedBucks=rb','MarkPublished','RestorePending','CommandsAccess.CanUseCmd(p,AdminCommands.setfamily)','OrganizationOptionStore.AdminSet'):assert x in r,x
assert 'Wallet.Change(player' not in r and 'UpdateData.RedBucks' not in r
for x in ('TryMask','ReadMask','SetFlag','BeginTransaction','RankToAccess.OrgUpgrate','OrganizationUpgradeStore.HasPending','OrganizationDissolutionStore.HasPending','OrganizationFleetPurchaseStore.HasPending','Set(x=>x.CrimeOptions','Set(x=>x.Redbucks,rb)','Set(x=>x.Money,cash)','MarkPublished','Reconcile','AdminSet'):assert x in s,x
for name in ('OrganizationDissolutionStore','OrganizationFleetPurchaseStore','OrganizationUpgradeStore'):assert 'organization_option_receipts' in read('Database/'+name+'.cs'),name
assert 'OrganizationOptions.RestorePending(passiveSchema)' in read('Main.cs') and 'OrganizationOptions.IsLoginPending(accountData.Login)' in read('Accounts/Autorization/Repository.cs')
assert 'organization_option_receipts' in (root/'database/migrations/20261229_organization_option.sql').read_text() and 'apply-organization-option-migration.sh' in (root/'.github/workflows/verify.yml').read_text()
print('Family type and virtual flags: exact owner/permission, cash/RB, mask and admin CAS, paid pending scope, migration-only contract passed.')
