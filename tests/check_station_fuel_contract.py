"""Normal virtual fuel is exact-current, typed and durably conserved."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
business=read('Core/Businesses.cs')
assert 'public static void fillCar(ExtPlayer player, int lvl){}' in business,'untyped petrol still purchases'
assert '[RemoteEvent("petrol.buy")]' in business and 'StationFuel.Confirm' in business and 'StationFuel.Open' in business
assert 'CustomColShape.IsPointWithinColshape(shape,' in business
runtime=read('Core/StationFuel.cs');store=read('Database/StationFuelStore.cs')
assert 'player.VehicleSeat!=(int)VehicleSeat.Driver' in runtime and 'VehicleStreaming.GetEngineState' in runtime
assert 'ContainsFuelPoint' in runtime and 'CustomColShape.GetDataToEnum' in runtime and 'biz.OwnershipEpoch' in runtime
assert 'StationFuelStore.Buy' in runtime and 'StationFuelStore.MarkPublished' in runtime
assert 'Money.CommitStationFuel' in runtime and 'MechanicServiceBlocked=true' in runtime
assert 'BusinessShopStore.PrepareFuel' in store and 'db.Insert' in store
assert 'GetTable<StationFuelReceipt>()' in read('Main.cs') and 'StationFuel.RestorePending' in read('Main.cs')
assert 'if(requested==99999)' in runtime and 'RememberPending(q)' in runtime
assert 'callback.StartsWith("FuelLimitDraft:",StringComparison.Ordinal)' in read('Main.cs') and 'if(callback.StartsWith("fuelcontrol_",StringComparison.Ordinal))return;' in read('Main.cs')
assert 'StationFuel.TrySetVehicleFuel' in read('Core/Vehicle.cs') and 'StationFuel.ConsumeGasCan' in read('Chars/Repository.cs') and 'Items.CommitBatch' in runtime
root=src.parents[2]
native=(root/'src_client/vehicle/petrol.js').read_text();cef=(root/'src_cef/src/views/player/gasStation/index.svelte').read_text()
assert "callRemote('petrol.buy'" in native and "callRemote('petrol'," not in native
assert 'window.stationFuelQuote' in native and 'window.stationFuelQuote' in cef and 'quote' in cef
print('Typed gas station quote and exact settlement/bridge contract passed.')
