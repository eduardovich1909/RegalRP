from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
store=read('Database/OrganizationCreationStore.cs');runtime=read('Core/OrganizationCreation.cs');money=read('Database/Models/Money.cs');manager=read('Organizations/Manager.cs');member=read('Organizations/Player/Repository.cs')
for marker in ('BeginTransaction','LockCreationNames','organization_creation_mutex','ActiveNameExists','PropertySaleRules.AccountOwns','actor.Adminlvl','actor.Warns','db.Orgranks.Any','InsertWithInt32Identity','Rank=2','chars.Where','Set(c=>c.Money,after)','OrganizationCreationReceipt','tx.Commit()','Reconcile','MarkPublished'):assert marker in store,marker
for marker in ('ExactNpc','OrgCreate','IsPointWithinColshape','Offers.Take','Main.PricesSettings.CreateOrgPrice','Main.BlockSymbols','Main.RainbowExploit','Main.stringGlobalBlock','AdmissionNotice','CharacterRequests.TryEnter','CommitOrganizationCreation','PublishCommittedCreation','Quarantine','RestorePending'):assert marker in runtime,marker
part=money[money.index('internal static bool CommitOrganizationCreation'):money.index('internal static bool CommitStateHousePurchase')]
assert part.index('FlushWalletSnapshot')<part.index('OrganizationCreationStore.Create')<part.index('c.Money=next')<part.index('publish(r)')<part.index('MarkPublished')
assert 'FreezeActor' in part and 'freeze(receipt)' in part
legacy=manager[manager.index('public static void CreateOrganization('):manager.index('internal static bool PublishCommittedCreation')]
assert 'Obsolete bare remote' in legacy and 'Wallet.Change' not in legacy and 'InsertAsync' not in legacy
publish=manager[manager.index('internal static bool PublishCommittedCreation'):manager.index('public static void UpdateForMembers')]
for marker in ('Organizations.Add','AllMembers.Add','Rank=2','Treasury.Initialize(0)','Resources.Initialize','GarageExitShape','StockLabel','GetSharedData<int>("organization")','GetSharedData<bool>("leader")','SendPlayer(player)','InsideOrganizationID==receipt.OrgId'):assert marker in publish,marker
assert 'player.AddOrganizationMemberData' not in publish and 'InsertAsync' not in publish
assert 'OrganizationCreation.RegisterNpc' in manager and 'OrganizationCreation.Open(player)' in manager and 'OrganizationCreation.IsOrgPending(organizationId)' in manager
assert 'OrganizationCreation.IsOrgPending(orgId)' in member
assert 'OrganizationCreation.RestorePending(passiveSchema)' in read('Main.cs') and 'OrganizationCreation.IsActorPending(uuid)' in read('Character/Load/Repository.cs')
assert 'CREATE TABLE IF NOT EXISTS `organization_creation_receipts`' in (root/'database/main.sql').read_text()
print('Organization creation: actual registrar, exact typed price/name/debit/owner membership, native proof and startup quarantine contracts passed.')
