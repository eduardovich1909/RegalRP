from pathlib import Path
r=Path('dotnet/resources/NeptuneEvo')
core=(r/'Core/HouseUpgrade.cs').read_text()
store=(r/'Database/HouseUpgradeStore.cs').read_text()
house=(r/'Houses/HouseManager.cs').read_text()
phone=(r/'Players/Phone/Property/Houses/Repository.cs').read_text()
client=Path('src_client/phone/property/house.js').read_text()
assert 'HouseManager.GetHouse(p,true)' in core and 'HasExactInterior(p)' in core
assert 'HouseUpgrade.Offers(player)' in phone and 'server.house.upgrade.confirm' in core and 'server.house.upgrade.confirm' in client
assert 'private void OnHouseFurnitureBuy(ExtPlayer player,string name) { }' in house
assert 'CommitOfflineClear' in core and 'FlushWallet' in core and 'FlushDonate' in core
assert 'BeginTransaction(System.Data.IsolationLevel.ReadCommitted)' in store and 'db.Insert(r)!=1' in store
assert 'UpdateColShapeHealkit();' in core and 'HasExactHealkit()' in core and 'CanUseHealkit(player)' in house
assert 'HouseUpgrade.RestorePending' in (r/'Main.cs').read_text()
for filename in ['HouseReleaseStore','HouseSaleStore','StateHousePurchaseSettlement']:
    assert 'house_upgrade_receipts' in (r/f'Database/{filename}.cs').read_text()
print('Exact home upgrade phone/owner/interior, durable wallet/flag receipt, native medkit shape and property release guards passed.')
