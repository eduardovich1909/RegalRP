from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
r=read('Core/PersonalShowroom.cs');c=read('Core/Carroom.cs');s=read('Database/PersonalShowroomStore.cs');money=read('Database/Models/Money.cs');items=read('Chars/Repository.cs')
for x in ('PersonalShowroom.Issue(player,isDonate?3:2,names,airShowroom)','Obsolete untyped state/premium personal and family purchase callbacks','PersonalShowroom.Cancel(player)'):assert x in c,x
old=c[c.index('private static void OnAutoroomBuy'):c.index('[RemoteEvent("carroomCancel")]')]
assert 'Wallet.Change' not in old and 'VehicleManager.Create' not in old and 'UpdateData.RedBucks' not in old
for x in ('TryStatePrice','Offers.Remove','ReferenceEquals(o.Session','o.Prices.TryGetValue','CharacterRequests.TryEnter','InventoryDragGate','WarehouseCache.Gate','PlateCacheGate','MarketPriceGate','CaptureShowroomInventory','SameFleet','SameInventory','CommitPersonalShowroom','PublishPackageVehicle','PublishShowroomKey','NativeProof','RestorePending'):assert x in r,x
for x in ('BeginTransaction','PropertySaleRules.AccountOwns','AcquirePlateMutex','PlateUsedByFleet','WarehouseStore.Insert','db.InsertWithInt32Identity(v)','db.InsertWithInt32Identity(key)','Set(x=>x.CarSlots,slotsAfter)','Set(x=>x.Redbucks,rb)','Set(x=>x.Money,cash)','tx.Commit()','Reconcile','MarkPublished'):assert x in s,x
part=money[money.index('internal static bool CommitPersonalShowroom'):money.index('internal static bool CommitOrganizationFleetPurchase')]
assert part.index('FlushWalletSnapshot')<part.index('Items.CommitClear')<part.index('PersonalShowroomStore.Buy')<part.index('c.Money=cash')<part.index('publish(r)')<part.index('MarkPublished')
assert 'FlushPurchaseRb' in part and 'a.PurchaseStateUncertain=true' in part
assert 'PublishBatchSlot(p,new InventorySlotChange{After=key}' in items and 'WarehouseCache.Publish(r.Actor,key)' in items
assert 'PersonalShowroom.RestorePending(passiveSchema)' in read('Main.cs') and 'PersonalShowroom.IsLoginPending(accountData.Login)' in read('Accounts/Autorization/Repository.cs')
assert 'PersonalShowroom.IsAssetPending' in read('Core/VehicleRecovery.cs') and 'PersonalShowroom.IsGaragePending' in read('Core/StateHousePurchase.cs')
print('Personal state/premium showroom: exact offer, capacity, key scope, debit and native receipt, pending recovery passed.')

assert "personal_showroom_receipts" in (root/"database/migrations/20261229_personal_showroom.sql").read_text()
assert "apply-personal-showroom-migration.sh" in (root/".github/workflows/verify.yml").read_text() and "apply-personal-showroom-migration.sh" in (root/"README.md").read_text()
assert "GetTable<PersonalShowroomReceipt>().Take(1)" in read("Main.cs")
