from pathlib import Path
d=Path('dotnet/resources/NeptuneEvo')
r=(d/'Core/VehicleTuning.cs').read_text()
s=(d/'Database/VehicleTuningStore.cs').read_text()
biz=(d/'Core/Businesses.cs').read_text()
house=(d/'Houses/HouseManager.cs').read_text()
j=Path('src_client/shop/custom/index.js').read_text()
for callback in ['RemoteEvent_buyTuning','RemoteEvent_buyGosTuning','RemoteEvent_orgBuyTuning','RemoteEvent_exitTuning']:
    assert callback in biz and ' { }' in next(x for x in biz.splitlines() if callback in x)
assert 'VehicleTuning.Open(player,vehicle,0,bizId)' in biz and 'VehicleTuning.Open(player,vehicle,1,bizId)' in biz
assert 'VehicleTuning.Open(player,vehiclePlayer,2,-1)' in house and 'CanBoardAircraft' in house
assert 'server.custom.confirm' in r and 'server.custom.confirm' in j and 'server.custom.leave' in j
assert 'CommitStationFuel' in r and 'PrepareShopSnapshot' in r and 'Items.CommitBatch' in r
assert 'TuningRules.Selection' in r and 'OrgVehicleGovSaleStore.CanAccess' in s and 'RankToAccess.OrgTuning' in s
assert 'BeginTransaction(System.Data.IsolationLevel.ReadCommitted)' in s and 'db.Insert(r)!=1' in s and 'MarkPublished' in s
assert 'VehicleTuning.RestorePending' in (d/'Main.cs').read_text()
assert 'FreezeExact' in r and 'FreezeRenameBanks' in r and 'PurchaseProgressUncertain' in r
for name in ['VehicleGovSaleStore','OrgVehicleGovSaleStore','VehicleSaleStore','VehicleRepairStore','StationFuelStore','GasCanStore','PlateStore']:
    assert 'vehicle_tuning_receipts' in (d/f'Database/{name}.cs').read_text()
print('Tuning exact menus, key/keyring/fleet context, durable stock+wallet+asset, receipt and cross-operation source contract passed.')
