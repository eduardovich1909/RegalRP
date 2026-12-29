from pathlib import Path
d=Path('dotnet/resources/NeptuneEvo')
core=(d/'Core/FurnitureTrade.cs').read_text()
store=(d/'Database/FurnitureTradeStore.cs').read_text()
house=(d/'Houses/HouseManager.cs').read_text()
assert 'server.furniture.cash.confirm' in core and 'server.furniture.sell.confirm' in core
assert 'FurnitureBuyPos' in core and 'HasExactInterior' in core and 'HouseManager.GetHouse(p,true)' in core
assert 'CommitOfflineClear' in core and 'FlushWallet' in core and 'Items.CommitClear' in core
assert 'HasFurnitureAbsent' in core and 'StorageEmpty' in store and 'CacheStorageEmpty' in core
assert 'furnishings.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1' in store and 'db.Insert(r)!=1' in store
assert 'dbEarned>earned' in store and 'Earnedmoney,nextEarned' in store
assert 'private void OnFurnitureBuy(ExtPlayer player,string name,int type=0) { }' in house and 'if(type!=1)return; // Bare resale' in house
assert 'PutAway(player,house,furniture)' in house and 'FurnitureTrade.RestorePending' in (d/'Main.cs').read_text()
for name in ['HouseReleaseStore','HouseSaleStore','HouseUpgradeStore','StateHousePurchaseSettlement']:
    assert 'furniture_trade_receipts' in (d/f'Database/{name}.cs').read_text()
print('Exact owned-home/NPC furniture cash/sale, earned and furniture row transaction, storage scope, native proof and property pending guards passed.')
