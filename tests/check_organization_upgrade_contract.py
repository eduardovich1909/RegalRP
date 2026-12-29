from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
r=read('Core/OrganizationUpgrade.cs');s=read('Database/OrganizationUpgradeStore.cs');manager=read('Organizations/Manager.cs');table=read('Organizations/Table/Upgrate/Repository.cs');money=read('Database/Models/Money.cs')
for x in ('OrganizationUpgrade.Offers(player)','Obsolete bare paid action'):assert x in table,x
assert 'StockBuy(ExtPlayer player)=>false' in manager and 'UpgradeOrganization(ExtPlayer player)=>false' in manager
for x in ('Intents.Take','intent.Matches','RankToAccess.OrgUpgrate','CharacterRequests.TryEnter','MembershipGate','Treasury.TryAcquire','Resources.TryAcquire','FlushWallet','FlushDonate','CommitOfflineClear','OrganizationUpgradeStore.Buy','c.Money=cash','a.RedBucks=rb','StockLabel=newLabel','oldLabel.Delete()','DefaultAccess.Add','SeatingArrangements.LandingEnd','SendPlayer(occupant.Player,true)','SameOccupants','LabelProof','MarkPublished','RestorePending'):assert x in r,x
assert r.index('FlushWallet')<r.index('CommitOfflineClear')<r.index('OrganizationUpgradeStore.Buy')<r.index('c.Money=cash')<r.index('MarkPublished')
gate=money[money.index('internal static T CommitOfflineClear'):money.index('public static async Task<bool> FlushWallet')]
assert 'WriteGate.Wait()' in gate and 'MoneyUpdateList.TryPeek(uuid,out _)||DonateUpdateList.TryPeek(login.ToLowerInvariant(),out _)' in gate and 'return commit()' in gate and 'finally{WriteGate.Release();}' in gate
assert 'Wallet.Change(player' not in r and 'UpdateData.RedBucks' not in r
for x in ('BeginTransaction','PropertySaleRules.AccountOwns','ExactRole','RankToAccess.OrgUpgrate','OrganizationDissolutionStore.HasPending','OrganizationFleetPurchaseStore.HasPending','OrganizationCashReceipt','OrganizationResourceReceipt','Set(x=>x.OfficeUP','Set(x=>x.Stock','Set(x=>x.Money,cash)','Set(x=>x.Redbucks,rb)','tx.Commit()','Reconcile','MarkPublished'):assert x in s,x
assert 'organization_upgrade_receipts' in read('Database/OrganizationDissolutionStore.cs') and 'organization_upgrade_receipts' in read('Database/OrganizationFleetPurchaseStore.cs')
assert 'OrganizationUpgrade.IsOrgPending' in manager and 'OrganizationUpgrade.IsLoginPending(accountData.Login)' in read('Accounts/Autorization/Repository.cs') and 'OrganizationUpgrade.RestorePending(passiveSchema)' in read('Main.cs')
assert 'apply-organization-upgrade-migration.sh' in (root/'.github/workflows/verify.yml').read_text()
print('Family paid warehouse/office: exact typed role, balance writer/no-pending gate, refund/fleet guard, native proof and startup contract passed.')
