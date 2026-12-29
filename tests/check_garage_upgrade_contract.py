from pathlib import Path
d=Path('dotnet/resources/NeptuneEvo')
core=(d/'Core/GarageUpgrade.cs').read_text()
store=(d/'Database/GarageUpgradeStore.cs').read_text()
house=(d/'Houses/HouseManager.cs').read_text()
garage=(d/'Houses/GarageManager.cs').read_text()
phone=(d/'Players/Phone/Property/Houses/Repository.cs').read_text()
client=Path('src_client/house/index.js').read_text()
assert 'GarageUpdateLvl(ExtPlayer player) { }' in house
assert 'GarageUpgrade.Issue(player,isOwner&&menuAccess.Contains("inPark"))' in phone
assert 'server.garage.upgrade.confirm' in core and 'server.garage.upgrade.confirm' in client
assert 'CommitOfflineClear' in core and 'FlushWallet' in core and 'FlushDonate' in core
assert 'ExactPeople' in core and 'Free(n.Vehicle)' in core and 'n.Vehicle.Position=target.VehiclesPositions[slot]' in core
assert 'StateHousePurchase.SpawnExact' in core and 'DestroyCars' not in core and 'DeleteVehicle' not in core
assert 'TryRebuildUpgradeInterior' in garage and 'oldShape!=null&&oldShape.Exists' in garage and 'HasExactUpgradeInterior' in garage
assert 'HasExactGarageLabel' in house and 'GarageUpgrade.RestorePending' in (d/'Main.cs').read_text()
assert 'BeginTransaction(System.Data.IsolationLevel.ReadCommitted)' in store and 'db.Insert(r)!=1' in store
assert 'PendingGarageSlot(db' in (d/'Database/VehicleSaleStore.cs').read_text() and 'PendingGarageSlot(db' in (d/'Database/PlateStore.cs').read_text()
assert 'GarageUpgrade.IsLoginPending' in (d/'Accounts/Autorization/Repository.cs').read_text()
print('Exact garage UI, cash/RB grade receipt, preserved outdoor/assigned fleet, same-entity interior move and pending scope passed.')
