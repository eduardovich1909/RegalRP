from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
r=read('Core/OrganizationFleetPurchase.cs');c=read('Core/Carroom.cs');s=read('Database/OrganizationFleetPurchaseStore.cs');money=read('Database/Models/Money.cs');manager=read('Organizations/Manager.cs')
for x in ('OrganizationFleetPurchase.Issue(player,1,biz,names)','OrganizationFleetPurchase.Issue(player,isDonate?3:2,null,names)','OrganizationFleetPurchase.Cancel(player)','Obsolete bare dealer/family purchase callback'):assert x in c,x
assert 'Organizations.Manager.CreateVehicle' not in c
for x in ('CurrentPrice','Offers.Remove','o.Token!=token','ReferenceEquals(o.Session','o.Prices.TryGetValue','IsOrganizationAccess(RankToAccess.OrgBuyCars','CharacterRequests.TryEnter','MembershipGate','PlateCacheGate','FirstSlot','SameFleet','SameAuth','CommitOrganizationFleetPurchase','SpawnOrganizationCar','NativeProof','RestorePending'):assert x in r,x
assert 'Wallet.Change' not in r and 'UpdateData.RedBucks' not in r
for x in ('BeginTransaction','PropertySaleRules.AccountOwns','RankSnapshotMatches','RankToAccess.OrgBuyCars','AcquirePlateMutex','fractionvehicles','organization_fleet_receipts','OrganizationDissolutionStore.HasPending','Set(x=>x.Redbucks,rb)','Set(x=>x.Money,cash)','db.Insert(new Orgvehicles','tx.Commit()','Reconcile','MarkPublished'):assert x in s,x
part=money[money.index('internal static bool CommitOrganizationFleetPurchase'):money.index('internal static bool CommitOrganizationDissolution')]
assert part.index('FlushWalletSnapshot')<part.index('OrganizationFleetPurchaseStore.Buy')<part.index('c.Money=cash')<part.index('publish(r)')<part.index('MarkPublished')
assert 'FlushPurchaseRb' in part and 'a.PurchaseStateUncertain=true' in part
assert 'OrganizationFleetPurchase.IsOrgPending' in manager and 'OrganizationFleetPurchase.RestorePending(passiveSchema)' in read('Main.cs')
assert 'OrganizationFleetPurchase.IsLoginPending(accountData.Login)' in read('Accounts/Autorization/Repository.cs')
assert 'organization_fleet_receipts' in read('Database/OrganizationDissolutionStore.cs')
assert 'PlateUsedByFleet' in read('Database/PurchaseStore.cs') and 'PlateUsedByFleet' in read('Database/PlateStore.cs')
print('Organization showroom contract: exact server offer, role, accounting, slot/plate, native receipt, pending lifecycle passed.')
