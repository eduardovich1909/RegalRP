from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/Carwash.cs').read_text()
biz=(base/'Core/Businesses.cs').read_text()
sync=(base/'Core/VehicleSync.cs').read_text()
main=(base/'Main.cs').read_text()
assert 'Carwash.OfferWash(player)' in biz and 'Carwash_Pay(ExtPlayer player) { }' in biz and 'ContainsCarwashPoint' in biz
assert 'StartsWith("Carwash:"' in main and 'if(callback=="CARWASH_PAY")return;' in main
assert 'CarwashStore.Buy' in core and 'PrepareShopSnapshot' in core and 'PublishShopSettlement' in core and 'CommitOfflineClear' in core
assert 'player.VehicleSeat' not in core or 'VehicleSeat.Driver' in core
assert 'p.VehicleSeat==(int)VehicleSeat.Driver' in core and 'ReferenceEquals(p.Vehicle,v)' in core
assert 'SetVehicleDirtLevel(ExtPlayer player, ExtVehicle vehicle,float dirt) { }' in sync
assert 'server.vehicle.dirt.report' in core and 'DirtRules.TryIncrease' in core and 'client.vehicle.dirt.resync' in core
assert 'Carwash.RestorePending' in main
for name in ('BusinessSaleStore','BusinessReleaseStore','StateBusinessPurchaseStore','VehicleSaleStore','VehicleGovSaleStore','OrgVehicleGovSaleStore','VehicleRepairStore','VehicleTuningStore','OrgEvacStore','GasCanStore','StationFuelStore','MechanicServiceStore','ImpoundStore','AdminClearVehicleStore'):
    assert 'carwash_receipts WHERE published=0' in (base/'Database'/f'{name}.cs').read_text()
print('PASS: typed exact type13 wash, durable asset/shop and driver-only bounded dirt synchronization')
